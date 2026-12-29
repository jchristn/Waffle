namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;
    using Waffle.Telemetry;
    using Waffle.Workspaces;

    /// <summary>
    /// Runs evaluations with WaffleEvaluator and task packs with TaskPackEvaluator, for API endpoints, harnesses and
    /// commands, with or without a judge. Journals in the work folder let a restarted runner continue a run without
    /// repeating finished trials. Thread safe.
    /// </summary>
    public class EvaluatorRunnerExecutor : IRunnerExecutor, IDisposable
    {
        /// <summary>
        /// What follows the run id in the telemetry of the run's task packs.
        /// </summary>
        public const string PacksRunSuffix = "/packs";

        private readonly RunnerHttpTransport _Transport = new RunnerHttpTransport();
        private bool _Disposed = false;

        /// <inheritdoc />
        public IReadOnlyCollection<string> Capabilities { get; } = new List<string>
        {
            RunnerCapabilities.Api, RunnerCapabilities.Harness, RunnerCapabilities.Command, RunnerCapabilities.Judge, RunnerCapabilities.Suites,
            RunnerCapabilities.Profiles, RunnerCapabilities.Performance, RunnerCapabilities.Packs, RunnerCapabilities.Resume, RunnerCapabilities.SuiteChanges
        };

        /// <inheritdoc />
        public async Task<RunnerRunResult> RunAsync(RunnerRunContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            RunnerRunResult result = new RunnerRunResult();
            try
            {
                EvaluationRequest request = RunnerRequestMapper.ToRequest(context.Offer);
                if (context.SuiteFiles.Count > 0)
                {
                    // One source, because a suite file finds its fixtures only in its own.
                    request.SuiteSources.Clear();
                    request.SuiteSources.Add(new RunnerSuiteSource(context.Offer.Settings.Suites, context.SuiteFiles));
                }
                if (request.Profile != null) RunnerProfileReader.Lower(request.Profile, context.Limits, context.Offer.CaptureContent);
                // Read before anything runs, so that a changed pack ends the run at once, and from then on kept in memory.
                List<TaskPack> packs = await LoadPacksAsync(context, token).ConfigureAwait(false);
                bool measures = request.Profile != null && request.Profile.Steps.ContainsKey(RunStepEnum.Performance) && RunnerProfileReader.Enabled(request.Profile, RunStepEnum.Performance);
                if (measures) Measure(context, request);
                RunnerJournalFiles journals = new RunnerJournalFiles(context.WorkFolder);
                RunnerGatedLimiter limiter = new RunnerGatedLimiter(context.Gate, context.Limiter, context.Offer.RunId, context.Offer.Group);
                if (packs.Count < 1 || measures || RunnerProfileReader.Enabled(request.Profile, RunStepEnum.Behavior))
                {
                    EvaluationReport report = await EvaluateAsync(context, request, limiter, journals, token).ConfigureAwait(false);
                    result.Report = report;
                    ReportMessage? unmeasured = PerformanceOutcome.Problem(report);
                    result.Outcome = report.Complete && unmeasured == null ? RunnerRunOutcomeEnum.Completed : RunnerRunOutcomeEnum.Incomplete;
                    result.Reason = report.IncompleteReason ?? unmeasured?.Text;
                }
                if (packs.Count > 0 && RunnerProfileReader.Enabled(request.Profile, RunStepEnum.Packs))
                {
                    result.Packs = await RunPacksAsync(context, request, packs, result.Report, limiter, journals, token).ConfigureAwait(false);
                    if (!result.Packs.Complete && !token.IsCancellationRequested)
                    {
                        result.Outcome = RunnerRunOutcomeEnum.Incomplete;
                        result.Reason = (result.Reason == null ? "" : result.Reason + " ") + "Task packs: " + (result.Packs.StopReason ?? "not every trial ran") + ".";
                    }
                }
                return result;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested && result.Report != null)
            {
                // The evaluation before the packs is worth keeping.
                result.Outcome = RunnerRunOutcomeEnum.Incomplete;
                result.Reason = "The run was stopped before the task packs ended.";
                return result;
            }
            catch (WaffleException ex)
            {
                result.Outcome = RunnerRunOutcomeEnum.Failed;
                result.Code = RunnerErrorCodes.InvalidConfiguration;
                result.Reason = ex.Message;
                return result;
            }
        }

        /// <inheritdoc />
        public async Task<RunnerSubjectTestResult> TestSubjectAsync(SubjectSpec spec, Func<string, string?> environment, RunnerSecrets secrets, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(environment);
            ArgumentNullException.ThrowIfNull(secrets);
            using (ISubject subject = Create(spec, environment, secrets, _Transport, null))
            {
                SubjectProbeResult found = await SubjectProbe.RunAsync(subject, spec.EnableTools, token).ConfigureAwait(false);
                return new RunnerSubjectTestResult
                {
                    Success = found.Problem == null,
                    Code = found.Problem == null ? null : RunnerErrorCodes.EmptyReply,
                    Reason = found.Problem,
                    DurationMs = (long)found.DurationMs,
                    ServedModel = Short(found.ServedModel),
                    Reply = found.Problem == null ? found.Reply : null,
                    FirstOutputMs = found.FirstOutputMs,
                    OutputTokensPerSecond = found.OutputTokensPerSecond,
                    InputTokens = found.InputTokens,
                    OutputTokens = found.OutputTokens,
                    ReasoningTokens = found.ReasoningTokens,
                    ToolCalling = found.ToolCalling
                };
            }
        }

        /// <inheritdoc />
        public Task<List<string>> ListModelsAsync(SubjectSpec spec, Func<string, string?> environment, RunnerSecrets secrets, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(spec);
            ArgumentNullException.ThrowIfNull(environment);
            ArgumentNullException.ThrowIfNull(secrets);
            // This also puts the keys on the list of secrets, before they are used.
            Create(spec, environment, secrets, _Transport, null).Dispose();
            SubjectSpec copy = spec.Clone();
            copy.Transport = _Transport;
            return ModelDiscovery.ListAsync(copy, WithoutFallback(spec, environment), token);
        }

        /// <inheritdoc />
        public async Task<RunnerPackValidateResult> ValidatePackAsync(RunnerPackRule pack, string workFolder, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(pack);
            RunnerGuard.Text(workFolder, 4096, nameof(workFolder));
            TaskPack loaded = await RunnerPackFiles.LoadApprovedAsync(pack, token).ConfigureAwait(false);
            PackValidationResult found = await new TaskPackEvaluator { AllowCommands = true }.ValidatePackAsync(loaded, new LocalWorkspaceProvider { RootDirectory = workFolder }, token).ConfigureAwait(false);
            return new RunnerPackValidateResult
            {
                Success = found.Valid,
                Reason = found.Valid ? found.Complete ? null : "Some tasks were not checked, because they need a judge." : "The pack has problems.",
                Tasks = loaded.Manifest.Tasks.Count,
                Problems = found.Problems.Select(p => Line(p.ToString())).Where(p => p.Length > 0).Take(200).ToList()
            };
        }

        /// <summary>
        /// Telemetry options of an attempt: never more than the limits and the offer allow, with ids that no other attempt uses.
        /// </summary>
        /// <param name="context">Context. Not null.</param>
        /// <param name="secrets">Keys in use, which are removed from every record. Not null.</param>
        /// <returns>Options.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static TelemetryOptions Telemetry(RunnerRunContext context, IEnumerable<string?> secrets)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(secrets);
            return new TelemetryOptions
            {
                Level = Enum.Parse<TelemetryLevelEnum>(context.Limits.TelemetryLevel.ToString()),
                // Null keeps what the level says: all content at full, that of failed trials at standard.
                CaptureContent = context.Offer.CaptureContent ? null : false,
                SecretValues = secrets.OfType<string>().ToList(),
                RedactEndpoint = context.Offer.Settings.RedactEndpoint,
                // The record writer collects records too, so a short wait here costs little and a crash loses less.
                FlushIntervalMs = 100,
                Part = context.Attempt - 1
            };
        }

        /// <summary>
        /// Close the connections to endpoints.
        /// </summary>
        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// Close the connections to endpoints.
        /// </summary>
        /// <param name="disposing">Whether called from Dispose.</param>
        protected virtual void Dispose(bool disposing)
        {
            if (_Disposed) return;
            _Disposed = true;
            if (disposing) _Transport.Dispose();
        }

        private static string? Short(string? text)
        {
            return String.IsNullOrWhiteSpace(text) ? null : text.Length > 256 ? text.Substring(0, 256) : text;
        }

        private static Func<string, string?> WithoutFallback(SubjectSpec spec, Func<string, string?> environment)
        {
            // WAFFLE_API_KEY must not reach an endpoint that the server chose, unless the offer named it and the policy agreed.
            return name => String.Equals(name, SubjectFactory.FallbackApiKeyVariable, StringComparison.Ordinal) && !String.Equals(spec.ApiKeyEnv, name, StringComparison.Ordinal)
                && !spec.HeaderEnv.Exists(h => h.EndsWith("=" + name, StringComparison.Ordinal)) ? null : environment(name);
        }

        private static ISubject Create(SubjectSpec spec, Func<string, string?> environment, RunnerSecrets secrets, IHttpTransport transport, List<string>? values)
        {
            SubjectSpec copy = spec.Clone();
            copy.Transport = transport;
            SubjectBuildResult built = SubjectFactory.Create(copy, environment, null);
            secrets.Add(built.SecretValues.ToArray());
            values?.AddRange(built.SecretValues);
            return built.Subject ?? throw new WaffleConfigurationException("The subject could not be built.");
        }

        private static async Task<List<TaskPack>> LoadPacksAsync(RunnerRunContext context, CancellationToken token)
        {
            List<TaskPack> ret = new List<TaskPack>();
            foreach (RunnerPackRule rule in context.Packs) ret.Add(await RunnerPackFiles.LoadApprovedAsync(rule, token).ConfigureAwait(false));
            string? twice = ret.GroupBy(p => p.Id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).FirstOrDefault();
            if (twice != null) throw new WaffleConfigurationException("Two packs of the offer have the id '" + twice + "'.");
            return ret;
        }

        // The offer is stored with other white space than it came with.
        private static string Canonical(JsonElement? json)
        {
            return json == null ? "" : JsonNode.Parse(json.Value.GetRawText())?.ToJsonString() ?? "";
        }

        // What a run may use says nothing about the trials that it already has.
        private static string SettingsOf(RunnerRunSettings given)
        {
            JsonObject json = JsonNode.Parse(JsonSerializer.Serialize(given, RunnerJsonContext.Default.RunnerRunSettings))!.AsObject();
            foreach (string name in new List<string> { "maxTokensTotal", "maxCostUsd", "maxRequests" }) json.Remove(name);
            return json.ToJsonString();
        }

        private static string TrialKey(string start, string caseId, int trial)
        {
            return start + ":trial:" + caseId + "#" + trial.ToString(CultureInfo.InvariantCulture);
        }

        private static void WritePackTrial(RunnerRunContext context, string start, TaskResult result)
        {
            // One that a limit left without a verdict runs again, and its record is written only once.
            if (result.BudgetReached || context.Records == null || context.Limits.TelemetryLevel == RunnerTelemetryLevelEnum.Summary) return;
            string key = start + ":pack:" + result.Pack + "/" + result.Task + "#" + result.Trial.ToString(CultureInfo.InvariantCulture);
            context.Records.WriteOnce(key, "packTrial", RunnerPackJournal.Text(result), RunnerPackJournal.Text(RunnerPackContent.Without(result)));
        }

        private static string Line(string text)
        {
            return RunnerGuard.Clip(String.Concat(text.Select(c => Char.IsControl(c) ? ' ' : c)).Trim(), 1024)!;
        }

        private static string Folder(RunnerRunContext context, string name)
        {
            string ret = Path.Combine(context.WorkFolder, name);
            RunnerFiles.EnsureFolder(ret);
            return ret;
        }

        private static string? WriteTrial(RunnerRunContext context, string start, string caseId, string dimension, int trial, TrialResult result)
        {
            if (context.Records == null || result.Status == TrialStatusEnum.NotRun || context.Limits.TelemetryLevel == RunnerTelemetryLevelEnum.Summary) return null;
            string key = TrialKey(start, caseId, trial);
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter json = new Utf8JsonWriter(stream))
                {
                    json.WriteStartObject();
                    json.WriteString("caseId", caseId);
                    json.WriteString("dimension", dimension);
                    json.WriteNumber("trial", trial);
                    json.WritePropertyName("result");
                    JsonSerializer.Serialize(json, result, ReportJsonContext.Default.TrialResult);
                    json.WriteEndObject();
                }
                context.Records.WriteOnce(key, "trial", Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length), WithoutContent(caseId, dimension, trial, result));
            }
            return key;
        }

        private static string WithoutContent(string caseId, string dimension, int trial, TrialResult result)
        {
            // Evidence and error text can quote the prompt or the reply.
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter json = new Utf8JsonWriter(stream))
                {
                    json.WriteStartObject();
                    json.WriteString("caseId", caseId);
                    json.WriteString("dimension", dimension);
                    json.WriteNumber("trial", trial);
                    json.WriteStartObject("result");
                    json.WriteString("status", result.Status.ToString());
                    json.WriteNumber("score", result.Score);
                    json.WriteNumber("durationMs", result.DurationMs);
                    json.WriteNumber("requests", result.Requests);
                    json.WriteNumber("retries", result.Retries);
                    json.WriteStartArray("checks");
                    foreach (CheckResult check in result.Checks)
                    {
                        json.WriteStartObject();
                        json.WriteString("id", check.Id);
                        json.WriteString("status", check.Status.ToString());
                        json.WriteBoolean("required", check.Required);
                        json.WriteEndObject();
                    }
                    json.WriteEndArray();
                    json.WriteEndObject();
                    json.WriteEndObject();
                }
                return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
            }
        }

        // Whatever is left out here comes from the run and from the step of the profile.
        private static void Measure(RunnerRunContext context, EvaluationRequest request)
        {
            // The limits of the offer hold for the whole run.
            request.LimitsCoverSteps = true;
            if (String.Equals(context.Subject.Access, "harness", StringComparison.OrdinalIgnoreCase)) request.SkippedSteps[RunStepEnum.Performance] = "it measures single requests, which a harness does not send";
            else request.Performance = new PerformanceRequest { MaxConcurrency = Math.Clamp(context.Limits.Concurrency, 1, 1024), Progress = context.Measured == null ? null : new RunnerMeasureProgress(context.Measured) };
        }

        private static Dictionary<string, string> Values(TrialEvent e)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>
            {
                { "case", e.CaseId },
                { "trial", e.Trial.ToString(CultureInfo.InvariantCulture) },
                { "errorClass", JsonNamingPolicy.CamelCase.ConvertName((e.Failure ?? SubjectFailureEnum.Unknown).ToString()) }
            };
            if (e.Attempt != null) ret["attempt"] = e.Attempt.Value.ToString(CultureInfo.InvariantCulture);
            if (e.MaxRetries != null) ret["maxRetries"] = e.MaxRetries.Value.ToString(CultureInfo.InvariantCulture);
            if (e.Error != null) ret["error"] = e.Error;
            return ret;
        }

        private static void WriteEvent(RunnerRunContext context, string type, string code, Dictionary<string, string>? values, string? message)
        {
            if (context.Records == null || context.Limits.TelemetryLevel == RunnerTelemetryLevelEnum.Summary) return;
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter json = new Utf8JsonWriter(stream))
                {
                    json.WriteStartObject();
                    json.WriteString("event", type);
                    json.WriteString("message", message ?? "");
                    json.WriteString("code", code);
                    if (values != null)
                    {
                        json.WriteStartObject("parameters");
                        // An error can quote a prompt or a reply.
                        foreach (KeyValuePair<string, string> value in values) if (value.Key != "error" || context.Offer.CaptureContent) json.WriteString(value.Key, value.Value);
                        json.WriteEndObject();
                    }
                    json.WriteEndObject();
                }
                context.Records.Write("event", Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length), null);
            }
        }

        private ISubject Build(SubjectSpec spec, RunnerRunContext context, List<string> values)
        {
            return Create(spec, context.Environment, context.Secrets, context.Transport ?? _Transport, values);
        }

        private SubjectJudge? BuildJudge(RunnerRunContext context, List<string> values)
        {
            if (context.Judge == null || context.Offer.Judge == null) return null;
            ISubject subject = Build(context.Judge, context, values);
            return new SubjectJudge(subject, new JudgeOptions
            {
                Family = context.Offer.Judge.Family,
                Kappa = context.Offer.Judge.Kappa,
                Pricing = new PricingSettings { InputPerMillionTokens = context.Offer.Judge.InputPerMillionTokens, OutputPerMillionTokens = context.Offer.Judge.OutputPerMillionTokens },
                SubjectModel = context.Subject.Model,
                SubjectFamily = ModelFamily.Detect(context.Subject.Model)
            });
        }

        private async Task<EvaluationReport> EvaluateAsync(RunnerRunContext context, EvaluationRequest request, IConcurrencyLimiter limiter, RunnerJournalFiles journals, CancellationToken token)
        {
            request.Seed = context.Seed;
            request.Concurrency = Math.Min(context.Offer.Settings.Concurrency ?? RunnerProfileReader.Concurrency(request.Profile, RunStepEnum.Behavior) ?? 4, context.Limits.Concurrency);
            request.Limiter = limiter;
            if (request.Performance != null) request.Performance.Limiter = new RunnerPerformanceLimiter(context.Gate, limiter);
            request.SandboxRoot = Folder(context, "sandboxes");
            if (!context.Offer.CaptureContent) request.Transcripts = TranscriptRetentionEnum.None;

            using (ISubject subject = Build(context.Subject, context, request.SecretValues))
            using (SubjectJudge? judge = BuildJudge(context, request.SecretValues))
            {
                request.Subject = subject;
                request.Judge = judge;
                if (context.Records != null)
                {
                    request.Telemetry = Telemetry(context, request.SecretValues);
                    request.TelemetrySink = new RunnerTelemetrySink(context.Records, context.Attempt);
                }
                EvaluationReport? report = null;
                if (RunnerJournalFiles.HasLine(journals.TrialsPath))
                {
                    bool began = false;
                    try
                    {
                        report = await EvaluateAsync(context, request, journals, true, () => began = true, token).ConfigureAwait(false);
                    }
                    catch (WaffleConfigurationException ex) when (!began)
                    {
                        // Nothing ran yet. The journal is damaged or was written by another version.
                        journals.StartTrialsOver();
                        context.StartedOver?.Invoke(true, "The run starts over, because its journal cannot be used: " + ex.Message);
                    }
                }
                report ??= await EvaluateAsync(context, request, journals, false, null, token).ConfigureAwait(false);
                // The trace has the bodies.
                if (report.Performance != null) PerformanceContent.RemoveBodies(report.Performance);
                if (!context.Offer.CaptureContent) RunnerReportContent.Remove(report);
                return report;
            }
        }

        private static async Task<EvaluationReport> EvaluateAsync(RunnerRunContext context, EvaluationRequest request, RunnerJournalFiles journals, bool resume, Action? began, CancellationToken token)
        {
            string start = journals.TrialsStart;
            ConcurrentDictionary<string, bool> written = new ConcurrentDictionary<string, bool>(StringComparer.Ordinal);
            WaffleEvaluator evaluator = new WaffleEvaluator();
            evaluator.Events.TrialStarted = e =>
            {
                began?.Invoke();
                context.Gate.BeginTrial();
            };
            // Raised after the trial is in the journal, so a record is never sent for a trial that would run again.
            evaluator.Events.TrialMeasured = m =>
            {
                string? key = WriteTrial(context, start, m.CaseId, m.Dimension, m.Trial, m.Result);
                if (key != null) written[key] = true;
            };
            evaluator.Events.Retry = e => WriteEvent(context, "retry", RunnerEventCodes.RequestRetried, Values(e), e.Message);
            RunnerProgress progress = new RunnerProgress(p =>
            {
                // The evaluator reports in the flow of the trial that just ended.
                context.Gate.EndTrial();
                context.Progress?.Invoke(p);
            });
            using (FileRunJournal journal = new FileRunJournal(journals.TrialsPath))
            {
                if (resume)
                {
                    EvaluationReport report = await evaluator.ResumeAsync(request, journal, progress, token).ConfigureAwait(false);
                    // A crash can come between the journal and the record.
                    foreach (CaseResult c in report.Cases)
                        foreach (TrialResult t in c.Trials)
                            if (!written.ContainsKey(TrialKey(start, c.CaseId, t.Trial))) WriteTrial(context, start, c.CaseId, c.Dimension, t.Trial, t);
                    return report;
                }
                // What a crash left before the plan was whole holds nothing.
                File.Delete(journals.TrialsPath);
                request.Journal = journal;
                return await evaluator.RunAsync(request, progress, token).ConfigureAwait(false);
            }
        }

        private async Task<PackEvaluation> RunPacksAsync(RunnerRunContext context, EvaluationRequest behavior, List<TaskPack> packs, EvaluationReport? report, IConcurrencyLimiter limiter, RunnerJournalFiles journals, CancellationToken token)
        {
            RunnerRunSettings given = context.Offer.Settings;
            RunSettings settings = new RunSettings
            {
                AttemptTimeoutSeconds = given.AttemptTimeoutSeconds,
                TrialTimeoutSeconds = given.TrialTimeoutSeconds,
                StepTimeoutSeconds = given.StepTimeoutSeconds,
                RunTimeoutSeconds = given.RunTimeoutSeconds,
                PauseBetweenTrialsMs = given.PauseBetweenTrialsMs,
                Concurrency = Math.Min(given.Concurrency ?? RunnerProfileReader.Concurrency(behavior.Profile, RunStepEnum.Packs) ?? 4, context.Limits.Concurrency),
                Trials = given.Trials,
                MaxRetries = given.MaxRetries,
                RetryBaseDelayMs = given.RetryBaseDelayMs,
                RequestsPerMinute = given.RequestsPerMinute,
                Limits = given.LimitsIncludeJudge == null ? null : new RunLimits { IncludeJudge = given.LimitsIncludeJudge }
            };
            RunLimits? rest = null;
            using (ISubject subject = Build(context.Subject, context, behavior.SecretValues))
            using (SubjectJudge? judge = BuildJudge(context, behavior.SecretValues))
            using (RunnerCommandAgent? command = subject is IEpisodeSubject ? null : new RunnerCommandAgent(subject))
            {
                IEpisodeSubject agent = subject as IEpisodeSubject ?? command!;
                string identity = String.Join(",", packs.Select(p => p.ContentHash)) + " " + SettingsOf(given) + " " + Canonical(context.Offer.Profile);
                RunnerPackJournal journal = new RunnerPackJournal(journals.PacksPath, identity, context.Secrets);
                List<TaskResult> finished;
                try
                {
                    finished = journal.Read();
                }
                catch (WaffleConfigurationException ex)
                {
                    journals.StartPacksOver();
                    journal = new RunnerPackJournal(journals.PacksPath, identity, context.Secrets);
                    finished = new List<TaskResult>();
                    context.StartedOver?.Invoke(false, "The task packs start over, because their journal cannot be used: " + ex.Message);
                }
                if (given.MaxTokensTotal != null || given.MaxCostUsd != null || given.MaxRequests != null)
                {
                    // The limits hold for the whole run, and the measurements are a part of it.
                    PerformanceUsage? measured = report?.Performance?.Usage;
                    bool whole = given.LimitsIncludeJudge ?? behavior.Profile?.Defaults.Limits?.IncludeJudge ?? true;
                    UsageSummary used = report?.Usage ?? new UsageSummary();
                    // A cost of the judge that is not known cannot be counted. The evaluation warns about it.
                    long? tokens = given.MaxTokensTotal - (whole ? used.TokensWithJudge : used.TokensWithoutJudge) - (measured == null ? 0 : measured.InputTokens + measured.OutputTokens);
                    decimal? cost = given.MaxCostUsd - (used.EstimatedCostUsd ?? 0) - (whole ? used.JudgeCostUsd ?? 0 : 0) - (measured?.CostUsd ?? 0);
                    long? requests = given.MaxRequests - (whole ? used.RequestsWithJudge : used.Requests) - (measured?.Requests ?? 0);
                    // With trials from before, the evaluation sees by itself that nothing is left, and names them.
                    if (finished.Count < 1 && (tokens < 1 || cost <= 0 || requests < 1)) return new PackEvaluation { Complete = false, StopReason = "a token, cost or request limit of the run was reached" };
                    rest = new RunLimits { MaxTokens = tokens < 1 ? 1 : tokens, MaxCostUsd = cost <= 0 ? 0.000000001m : cost, MaxRequests = requests < 1 ? 1 : requests, IncludeJudge = whole };
                }
                string start = journals.PacksStart;
                foreach (TaskResult done in finished) WritePackTrial(context, start, done);
                RunnerPackCounter counter = new RunnerPackCounter(RunnerPackCounter.Plan(packs, behavior.Profile, settings), finished, context.PackTrials);
                PackEvaluation ret = await new TaskPackEvaluator { AllowCommands = true, Judge = judge }.EvaluatePacksAsync(new PackEvaluationRequest
                {
                    Packs = packs,
                    Profile = behavior.Profile,
                    Settings = settings,
                    RunLimits = rest,
                    Sampling = behavior.Sampling,
                    Pricing = behavior.Pricing,
                    Limiter = limiter,
                    LimiterScope = behavior.LimiterScope,
                    TokenBudget = behavior.TokenBudget,
                    Labels = behavior.Labels,
                    Finished = finished,
                    ReturnsPartialResult = true,
                    // An id of its own, because the evaluation before it has written the record of the run.
                    RunId = context.Offer.RunId + PacksRunSuffix,
                    Telemetry = context.Records == null ? null : Telemetry(context, behavior.SecretValues),
                    TelemetrySink = context.Records == null ? null : new RunnerTelemetrySink(context.Records, context.Attempt),
                    Workspaces = new RunnerWorkspaceProvider(new LocalWorkspaceProvider { RootDirectory = Folder(context, "workspaces") }, context.Gate),
                    Progress = new RunnerPackProgress(r =>
                    {
                        try
                        {
                            journal.Append(r);
                        }
                        catch (IOException ex)
                        {
                            WriteEvent(context, "notice", RunnerEventCodes.PackTrialRepeats, new Dictionary<string, string> { { "pack", r.Pack }, { "task", r.Task }, { "error", ex.Message } }, "A trial of " + r.Pack + "/" + r.Task + " is not in the journal and runs again after a restart: " + ex.Message);
                        }
                        WritePackTrial(context, start, r);
                        counter.Add(r);
                    })
                }, agent, token).ConfigureAwait(false);
                if (!context.Offer.CaptureContent) RunnerPackContent.Remove(ret);
                return ret;
            }
        }
    }
}

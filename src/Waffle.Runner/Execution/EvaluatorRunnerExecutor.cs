namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Hosting;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;
    using Waffle.Subjects;

    /// <summary>
    /// Runs evaluations with WaffleEvaluator. It has no journal, so an attempt after a restart starts over, with the same
    /// seed and so the same cases. It runs API endpoints, harnesses and commands, with or without a judge. Thread safe.
    /// </summary>
    public class EvaluatorRunnerExecutor : IRunnerExecutor, IDisposable
    {
        private readonly RunnerHttpTransport _Transport = new RunnerHttpTransport();
        private bool _Disposed = false;

        /// <inheritdoc />
        public IReadOnlyCollection<string> Capabilities { get; } = new List<string>
        {
            RunnerCapabilities.Api, RunnerCapabilities.Harness, RunnerCapabilities.Command, RunnerCapabilities.Judge, RunnerCapabilities.Suites
        };

        /// <inheritdoc />
        public async Task<RunnerRunResult> RunAsync(RunnerRunContext context, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(context);
            SubjectJudge? judge = null;
            try
            {
                EvaluationRequest request = RunnerRequestMapper.ToRequest(context.Offer.Settings);
                request.Seed = context.Seed;
                request.Concurrency = context.Limits.Concurrency;
                request.SandboxRoot = Path.Combine(context.WorkFolder, "sandboxes");
                Directory.CreateDirectory(request.SandboxRoot);
                if (!context.Offer.CaptureContent) request.Transcripts = TranscriptRetentionEnum.None;

                using (ISubject subject = Build(context.Subject, context, RequestPurposeEnum.Subject, request.SecretValues))
                {
                    request.Subject = subject;
                    if (context.Judge != null && context.Offer.Judge != null)
                    {
                        judge = new SubjectJudge(Build(context.Judge, context, RequestPurposeEnum.Judge, request.SecretValues), new JudgeOptions
                        {
                            Family = context.Offer.Judge.Family,
                            Kappa = context.Offer.Judge.Kappa,
                            SubjectModel = context.Subject.Model,
                            SubjectFamily = ModelFamily.Detect(context.Subject.Model)
                        });
                        request.Judge = judge;
                    }

                    WaffleEvaluator evaluator = new WaffleEvaluator();
                    evaluator.Events.TrialStarted = e => context.Gate.BeginTrial();
                    evaluator.Events.TrialGraded = e => WriteTrial(context, e);
                    evaluator.Events.Error = e => WriteTrial(context, e);
                    evaluator.Events.Retry = e => WriteEvent(context, "retry", e.Message);
                    RunnerProgress progress = new RunnerProgress(p =>
                    {
                        // The evaluator reports in the flow of the trial that just ended.
                        context.Gate.EndTrial();
                        context.Progress?.Invoke(p);
                    });
                    EvaluationReport report = await evaluator.RunAsync(request, progress, token).ConfigureAwait(false);
                    if (!context.Offer.CaptureContent) RemoveContent(report);
                    return new RunnerRunResult
                    {
                        Outcome = report.Complete ? RunnerRunOutcomeEnum.Completed : RunnerRunOutcomeEnum.Incomplete,
                        Reason = report.IncompleteReason,
                        Report = report
                    };
                }
            }
            catch (WaffleException ex)
            {
                return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Failed, Code = RunnerErrorCodes.InvalidConfiguration, Reason = ex.Message };
            }
            finally
            {
                judge?.Dispose();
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
                SubjectRequest request = new SubjectRequest { Sampling = new SamplingSettings { MaxTokens = 32, Temperature = 0 } };
                request.Messages.Add(new ChatMessage { Role = MessageRoleEnum.User, Content = "Reply with the single word: ready" });
                Stopwatch sw = Stopwatch.StartNew();
                SubjectResponse response = await subject.SendAsync(request, token).ConfigureAwait(false);
                return new RunnerSubjectTestResult { Success = true, DurationMs = sw.ElapsedMilliseconds, ServedModel = Short(response.ServedModel ?? subject.Info.ServedModel), Reply = response.Content };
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
        public Task<RunnerPackValidateResult> ValidatePackAsync(string folder, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(folder);
            return Task.FromResult(new RunnerPackValidateResult { Code = RunnerErrorCodes.Unsupported, Reason = "This runner cannot run task packs." });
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

        private static void WriteTrial(RunnerRunContext context, TrialEvent e)
        {
            if (context.Records == null || e.Result == null || context.Limits.TelemetryLevel == RunnerTelemetryLevelEnum.Summary) return;
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter json = new Utf8JsonWriter(stream))
                {
                    json.WriteStartObject();
                    json.WriteString("caseId", e.CaseId);
                    json.WriteString("dimension", e.Dimension);
                    json.WriteNumber("trial", e.Trial);
                    json.WritePropertyName("result");
                    JsonSerializer.Serialize(json, e.Result, ReportJsonContext.Default.TrialResult);
                    json.WriteEndObject();
                }
                context.Records.Write("trial", Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length), WithoutContent(e, e.Result));
            }
        }

        private static string WithoutContent(TrialEvent e, TrialResult result)
        {
            // Evidence and error text can quote the prompt or the reply.
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter json = new Utf8JsonWriter(stream))
                {
                    json.WriteStartObject();
                    json.WriteString("caseId", e.CaseId);
                    json.WriteString("dimension", e.Dimension);
                    json.WriteNumber("trial", e.Trial);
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

        private static void RemoveContent(EvaluationReport report)
        {
            foreach (CaseResult c in report.Cases)
            {
                foreach (TrialResult t in c.Trials)
                {
                    if (t.Error != null) t.Error = "removed";
                    foreach (CheckResult check in t.Checks) check.Evidence = null;
                }
            }
        }

        private static void WriteEvent(RunnerRunContext context, string type, string? message)
        {
            if (context.Records == null || context.Limits.TelemetryLevel == RunnerTelemetryLevelEnum.Summary) return;
            using (MemoryStream stream = new MemoryStream())
            {
                using (Utf8JsonWriter json = new Utf8JsonWriter(stream))
                {
                    json.WriteStartObject();
                    json.WriteString("event", type);
                    json.WriteString("message", message ?? "");
                    json.WriteEndObject();
                }
                context.Records.Write("event", Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length), null);
            }
        }

        private ISubject Build(SubjectSpec spec, RunnerRunContext context, RequestPurposeEnum purpose, List<string> values)
        {
            ISubject inner = Create(spec, context.Environment, context.Secrets, context.Transport ?? _Transport, values);
            return RunnerGatedSubject.Wrap(inner, context.Gate, context.Limiter, purpose, context.Offer.RunId);
        }
    }
}

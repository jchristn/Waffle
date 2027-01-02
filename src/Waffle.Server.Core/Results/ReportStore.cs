namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Endpoints;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Serialization;
    using Waffle.Configuration;
    using Waffle.Server.Core.Runs;
    using Waffle.Telemetry;
    using CaseResult = Waffle.Reporting.CaseResult;
    using JudgeVote = Waffle.Server.Core.Models.JudgeVote;
    using PerformanceSample = Waffle.Server.Core.Models.PerformanceSample;
    using ToolCallRecord = Waffle.Server.Core.Models.ToolCallRecord;

    /// <summary>
    /// Turns a report into rows that can be browsed, and gives reports back.
    /// </summary>
    public sealed class ReportStore
    {
        /// <summary>
        /// Field of the reference to the report without conversations, which retention keeps.
        /// </summary>
        public const string ReportField = "report";

        private const string _FullField = "fullReport";
        private const int _Preview = 500;
        private readonly IDatabase _Database;
        private readonly ContentStore _Store;
        private readonly ContentService _Content;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="database">Database.</param>
        /// <param name="store">Content store.</param>
        /// <param name="content">Content reader.</param>
        public ReportStore(IDatabase database, ContentStore store, ContentService content)
        {
            _Database = Require.NotNull(database, nameof(database));
            _Store = Require.NotNull(store, nameof(store));
            _Content = Require.NotNull(content, nameof(content));
        }

        /// <summary>
        /// Read a report file.
        /// </summary>
        /// <param name="json">Report as JSON in UTF-8.</param>
        /// <returns>Report.</returns>
        /// <exception cref="ServerException"><c>reportInvalid</c>.</exception>
        public static EvaluationReport Parse(byte[] json)
        {
            Require.NotNull(json, nameof(json));
            try
            {
                EvaluationReport ret = JsonReportWriter.Deserialize(new UTF8Encoding(false, true).GetString(json));
                HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
                if (ret.Cases.Any(c => String.IsNullOrWhiteSpace(c.CaseId) || !keys.Add(c.CaseId))) throw new ServerException(ErrorCodes.ReportInvalid, "The report has a case without an id, or two cases with the same id.");
                return ret;
            }
            catch (Exception e) when (e is ReportFormatException || e is JsonException || e is DecoderFallbackException || e is ArgumentException)
            {
                throw new ServerException(ErrorCodes.ReportInvalid, e is ReportFormatException ? e.Message : "The file is not a Waffle report.", null, null, e);
            }
        }

        /// <summary>
        /// Store a report as the result of a run, with all its rows and content, at once.
        /// </summary>
        /// <param name="run">Run. Its result fields are filled in. State and times stay as they are.</param>
        /// <param name="report">Report.</param>
        /// <param name="json">The report as it was received.</param>
        /// <param name="create">Whether the run is new.</param>
        /// <param name="batch">Batch to add to, or null for a new one.</param>
        /// <param name="packs">Results of task packs that are not in the report, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>What happened to the batch.</returns>
        public async Task<BatchOutcomeEnum> StoreAsync(Run run, EvaluationReport report, byte[] json, bool create, WriteBatch? batch = null, PackEvaluation? packs = null, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(report, nameof(report));
            Require.NotNull(json, nameof(json));
            batch ??= new WriteBatch();
            // Everybody who sees the run sees its warnings. The JSON is kept as it came.
            PerformanceContent.RemoveFromWarnings(report);
            PayloadBatch payloads = new PayloadBatch(_Store, run.TenantId, run.Id);
            Describe(run, report);
            packs ??= report.Packs;
            if (packs != null) PackRows.AddUsage(run, packs);
            run.ReportHash = FileSet.HashOf(json);
            if (create && report.Packs != null) PackRows.Count(run, report.Packs);
            await payloads.AddAsync(json, "application/json", "content", "run", run.Id, _FullField, token).ConfigureAwait(false);
            byte[] stripped = Encoding.UTF8.GetBytes(Strip(json, false));
            run.ReportPayloadId = await payloads.AddAsync(stripped, "application/json", "report", "run", run.Id, ReportField, token).ConfigureAwait(false);

            Dictionary<string, Trial> timed = new Dictionary<string, Trial>();
            StoredTrace stored = new StoredTrace();
            if (!create)
            {
                timed = await TimedAsync(run, token).ConfigureAwait(false);
                stored = await StoredTrace.ReadAsync(_Database, run, token).ConfigureAwait(false);
                batch.DeleteChildren<RunDimension>(run.Id).DeleteChildren<RunSubDimension>(run.Id).DeleteChildren<Check>(run.Id).DeleteChildren<Trial>(run.Id).DeleteChildren<RunCase>(run.Id);
                // Without a result in the report, what the trace brought is all there is.
                if (report.Performance != null) batch.DeleteChildren<PerformanceSample>(run.Id).DeleteChildren<PerformanceSummary>(run.Id);
            }
            if (create) batch.Add(new List<Run> { run }).Add(run.Labels.Select(l => new RunLabel { TenantId = run.TenantId, RunId = run.Id, Name = l.Key, Value = l.Value }).ToList());
            else batch.UpdateResult(run);
            if (create) batch.Add(Settings(run, report));
            if (create && report.Packs != null) batch.Add(PackRows.From(run, report.Packs));
            if (report.Performance != null) batch.Add(PerformanceRows.Samples(run, report.Performance)).Add(PerformanceRows.Summaries(run, report.Performance));
            await AddCasesAsync(batch, payloads, run, report, timed, stored, token).ConfigureAwait(false);
            payloads.AddTo(batch);
            return await _Database.ApplyAsync(batch, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Read the report of a run.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="transcripts">Whether to include conversations when they still exist.</param>
        /// <param name="evidence">Whether to include the evidence of checks.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>JSON in UTF-8.</returns>
        /// <exception cref="ServerException"><c>notFound</c>: the run has no report.</exception>
        public async Task<byte[]> ReadAsync(Run run, bool transcripts, bool evidence, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            if (run.ReportPayloadId == null) throw ServerException.NotFound("report", run.Id);
            if (transcripts && evidence)
            {
                PayloadReferenceFilter filter = new PayloadReferenceFilter { MaxResults = 1, OwnerType = "run", OwnerId = run.Id, Field = _FullField };
                PayloadReference? full = (await _Database.PayloadReferences.EnumerateAsync(TenantScope.For(run.TenantId), filter, false, token).ConfigureAwait(false)).Objects.FirstOrDefault();
                byte[]? json = await _Content.ReadAllAsync(run.TenantId, full?.PayloadId, token).ConfigureAwait(false);
                if (json != null) return json;
            }
            byte[] ret = await _Content.ReadAllAsync(run.TenantId, run.ReportPayloadId, token).ConfigureAwait(false) ?? throw new ServerException(ErrorCodes.ContentExpired, "The report no longer exists.");
            return evidence ? ret : Encoding.UTF8.GetBytes(Strip(ret, true));
        }

        /// <summary>
        /// Find out why another judge cannot grade the conversations of a run, from what is stored now.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>One of <see cref="ReplayProblems"/>, or null when one can.</returns>
        public async Task<string?> ReplayProblemAsync(Run run, CancellationToken token = default)
        {
            Require.NotNull(run, nameof(run));
            // A run of task packs alone never gets a report, so waiting for one would be the wrong advice.
            if (run.ReportPayloadId == null) return WithoutReport(run.Steps);
            return ReplayProblems.Of(Parse(await ReadAsync(run, true, true, token).ConfigureAwait(false)));
        }

        /// <summary>
        /// Why a run cannot be judged again as long as it has no report.
        /// </summary>
        /// <param name="steps">Steps of the run. Not null. Empty when they are not known.</param>
        /// <returns>One of <see cref="ReplayProblems"/>.</returns>
        internal static string WithoutReport(IReadOnlyList<string> steps)
        {
            Require.NotNull(steps, nameof(steps));
            return steps.Count > 0 && !steps.Contains(ReportSteps.Behavior) ? ReplayProblems.NoCases : ReplayProblems.NoReport;
        }

        /// <summary>
        /// Default name of an imported run.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <returns>Name.</returns>
        public static string NameOf(EvaluationReport report)
        {
            Require.NotNull(report, nameof(report));
            string subject = !String.IsNullOrWhiteSpace(report.Subject.Model) ? report.Subject.Model : report.Subject.Harness ?? report.Subject.Command ?? "subject";
            string ret = !String.IsNullOrWhiteSpace(report.Settings.Label) ? report.Settings.Label : subject + " " + report.Selection.Requested;
            return ret.Length > 256 ? ret.Substring(0, 256) : ret;
        }

        private static string Strip(byte[] json, bool evidence)
        {
            // A fresh copy, because the caller goes on using its report.
            EvaluationReport report = Parse(json);
            report.Transcripts = new Dictionary<string, TranscriptRecord>();
            if (report.Performance != null)
            {
                PerformanceContent.RemoveBodies(report.Performance);
                PerformanceContent.RemoveFromWarnings(report);
                if (evidence) PerformanceContent.Remove(report.Performance);
            }
            foreach (TrialResult trial in report.Cases.SelectMany(c => c.Trials))
            {
                trial.TranscriptRef = null;
                if (!evidence) continue;
                trial.Error = null;
                foreach (CheckResult check in trial.Checks) check.Evidence = null;
            }
            return JsonReportWriter.Serialize(report);
        }

        private static void Describe(Run run, EvaluationReport report)
        {
            List<TrialResult> trials = report.Cases.SelectMany(c => c.Trials).ToList();
            run.SubjectAccess = report.Subject.Access;
            run.Provider = report.Subject.Provider;
            run.Model = Blank(report.Subject.Model);
            run.ServedModel = report.Subject.ServedModel;
            run.SubjectName ??= run.Model ?? report.Subject.Harness ?? report.Subject.Command;
            run.EndpointHost = Uri.TryCreate(report.Subject.Endpoint, UriKind.Absolute, out Uri? uri) ? uri.Host : null;
            run.Hardware ??= EndpointHardware.Of(run.SubjectAccess, run.Provider, run.EndpointHost);
            run.Harness = report.Subject.Harness;
            run.JudgeModel = report.Judge?.Model;
            run.ConfigurationHash = Blank(report.ConfigurationHash);
            run.WaffleVersion = Blank(report.Tool.Version);
            run.ReportRunId = Blank(report.RunId);
            run.Seed = report.Settings.Seed;
            run.Trials = report.Settings.Trials;
            run.Selection = report.Selection.Requested.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToList();
            if (run.Source != RunSourceEnum.Server) run.Steps = ReportSteps.Of(report);
            run.OverallScore = report.Overall.Score;
            run.OverallLow = report.Overall.Low;
            run.OverallHigh = report.Overall.High;
            run.DimensionCount = report.Dimensions.Count;
            run.CaseCount = report.Cases.Count;
            // Only a run that ended early has trials that were planned and are missing.
            run.TrialCount = report.Complete ? trials.Count : Math.Max(trials.Count, run.TrialCount);
            run.CompletedTrials = trials.Count(t => t.Status == TrialStatusEnum.Graded || t.Status == TrialStatusEnum.Error);
            run.ErrorCount = trials.Count(t => t.Status == TrialStatusEnum.Error);
            run.NotApplicableCount = report.Dimensions.Sum(d => d.NotApplicable);
            run.ChecksTotal = trials.Sum(t => (long)t.Checks.Count(c => c.Required));
            run.ChecksPassed = trials.Sum(t => (long)t.Checks.Count(c => c.Required && c.Status == CheckStatusEnum.Passed));
            run.InputTokens = report.Usage.InputTokens;
            run.OutputTokens = report.Usage.OutputTokens;
            run.Requests = report.Usage.Requests;
            run.Retries = report.Usage.Retries;
            run.JudgeRequests = report.Usage.JudgeRequests;
            run.JudgeInputTokens = report.Usage.JudgeInputTokens;
            run.JudgeOutputTokens = report.Usage.JudgeOutputTokens;
            run.JudgeCostUsd = report.Usage.JudgeCostUsd;
            run.TokensEstimated = report.Usage.TokensEstimated || report.Usage.JudgeTokensEstimated;
            run.EstimatedCostUsd = report.Usage.EstimatedCostUsd;
            if (report.Replay != null) DescribeReplay(run, report.Replay);
            PerformanceUsage? measured = report.Performance?.Usage;
            run.MeasurementRequests = measured?.Requests ?? 0;
            run.MeasurementInputTokens = measured?.InputTokens ?? 0;
            run.MeasurementOutputTokens = measured?.OutputTokens ?? 0;
            run.MeasurementCostUsd = measured?.CostUsd;
            run.ReplayBlockedBy = ReplayProblems.Of(report);
            // The scores do not need the measurement, but a run that was asked for both is not whole without it.
            string? unmeasured = PerformanceOutcome.Problem(report)?.Text;
            run.Complete = report.Complete && unmeasured == null;
            run.IncompleteReason = report.IncompleteReason ?? unmeasured;
            run.Warnings = report.Warnings.Take(200).ToList();
            run.Strengths = report.Strengths;
            run.Weaknesses = report.Weaknesses;
            run.Messages = RunMessage.From(report.Messages, run.Warnings.Concat(run.Strengths).Concat(run.Weaknesses).Append(run.IncompleteReason));
            run.SuiteHashes = report.Suites.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First().Sha256);
            run.SuiteVersions = report.Suites.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First().Version.ToString(CultureInfo.InvariantCulture));
            run.SuitePhrases = PhrasesOf(report.Suites);
            if (run.Source == RunSourceEnum.Import) DescribeTests(run, report);
            run.Quantization = Blank(report.Subject.Quantization);
            run.ParameterSize = Blank(report.Subject.ParameterSize);
            run.ContextTokens = report.Subject.ContextTokens;
            run.Machine = Blank(report.Provenance.Machine);
            run.OperatingSystem = Blank(report.Provenance.Os);
            run.Processor = Blank(report.Provenance.Cpu);
            run.Runtime = Blank(report.Provenance.Runtime);
            run.CommandLine = report.Provenance.CommandLine;
        }

        internal static Dictionary<string, string> PhrasesOf(IEnumerable<SuiteInfo> suites)
        {
            return Require.NotNull(suites, nameof(suites)).Where(s => s.PhrasesHash != null).GroupBy(s => s.Id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().PhrasesHash!, StringComparer.Ordinal);
        }

        // A run of this server knows it from its start. The hash is made as for such a run, so that scores with the same changes meet.
        private static void DescribeTests(Run run, EvaluationReport report)
        {
            List<SuiteInfo> changed = report.Suites.Where(s => s.ChangesHash != null).ToList();
            if (changed.Count < 1) return;
            string text = String.Join("\n", changed.Select(s => s.Id + " " + s.ChangesHash).Order(StringComparer.Ordinal));
            run.ChangesHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
            run.FactoryTests = FactoryTestsEnum.Changed;
            // The report names them and leaves out which were off. A test that was off has no cases.
            HashSet<string> used = report.Cases.Select(c => c.Template).ToHashSet(StringComparer.Ordinal);
            run.ChangedTests = changed.SelectMany(s => s.ChangedTests ?? new List<string>()).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(1000).Select(t => new ChangedTest { Id = t, Enabled = used.Contains(t) }).ToList();
        }

        // The report repeats the usage of the run whose conversations it grades. That run counts it already.
        private static void DescribeReplay(Run run, ReplayInfo replay)
        {
            run.InputTokens = 0;
            run.OutputTokens = 0;
            run.Requests = 0;
            run.Retries = 0;
            run.JudgeRequests = replay.JudgeRequests;
            run.JudgeInputTokens = replay.JudgeInputTokens;
            run.JudgeOutputTokens = replay.JudgeOutputTokens;
            run.TokensEstimated = replay.TokensEstimated;
            run.EstimatedCostUsd = null;
            run.JudgeCostUsd = replay.EstimatedCostUsd;
        }

        // A report calls a case graded when it ran. With nothing but errors there is no grade.
        internal static string StatusOf(CaseResult c)
        {
            string ret = Lower(c.Status);
            return ret == "graded" && c.Trials.Count > 0 && c.Trials.TrueForAll(t => t.Status == TrialStatusEnum.Error) ? "error" : ret;
        }

        private static string? Blank(string? value)
        {
            return String.IsNullOrWhiteSpace(value) ? null : value;
        }

        internal static string Lower(string value)
        {
            return value.Length < 1 ? value : Char.ToLowerInvariant(value[0]) + value.Substring(1);
        }

        private static List<RunSetting> Settings(Run run, EvaluationReport report)
        {
            Dictionary<string, object?> values = new Dictionary<string, object?>
            {
                { "variants", report.Settings.Variants }, { "minCases", report.Settings.MinCasesPerDimension }, { "minCasesPerSubDimension", report.Settings.MinCasesPerSubDimension }, { "trials", report.Settings.Trials },
                { "seed", report.Settings.Seed }, { "maxErrorRate", report.Settings.MaxErrorRate }, { "maxContextTokens", report.Settings.MaxContextTokens }, { "maxToolIterations", report.Settings.MaxToolIterations },
                { "concurrency", report.Settings.Concurrency }, { "transcripts", report.Settings.Transcripts }, { "temperature", report.Subject.Sampling.Temperature }, { "topP", report.Subject.Sampling.TopP },
                { "maxTokens", report.Subject.Sampling.MaxTokens }, { "reasoningEffort", report.Subject.Sampling.ReasoningEffort }, { "samplingSeed", report.Subject.Sampling.Seed }
            };
            int position = 0;
            List<RunSetting> ret = new List<RunSetting>();
            foreach (KeyValuePair<string, object?> v in values)
            {
                RunSettingDescriptor? known = RunSettingCatalog.Find(v.Key);
                ret.Add(new RunSetting
                {
                    TenantId = run.TenantId, RunId = run.Id, Position = position++, Step = "behavior", Name = v.Key, Value = v.Value == null ? null : Convert.ToString(v.Value, CultureInfo.InvariantCulture), Origin = SettingOrigins.Report,
                    Group = known?.Group ?? "", Unit = String.IsNullOrEmpty(known?.Unit) ? null : known.Unit, AffectsResults = known?.AffectsResults
                });
            }
            return ret;
        }

        private async Task<Dictionary<string, Trial>> TimedAsync(Run run, CancellationToken token)
        {
            Dictionary<string, Trial> ret = new Dictionary<string, Trial>();
            TrialFilter filter = new TrialFilter { ParentId = run.Id, MaxResults = EnumerationQuery.MaxPageSize };
            do
            {
                EnumerationResult<Trial> page = await _Database.Trials.EnumerateAsync(TenantScope.For(run.TenantId), filter, true, token).ConfigureAwait(false);
                foreach (Trial trial in page.Objects) ret[trial.Id] = trial;
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            return ret;
        }

        private static async Task AddCasesAsync(WriteBatch batch, PayloadBatch payloads, Run run, EvaluationReport report, Dictionary<string, Trial> timed, StoredTrace stored, CancellationToken token)
        {
            List<RunCase> cases = new List<RunCase>();
            List<Trial> trials = new List<Trial>();
            List<Check> checks = new List<Check>();
            List<JudgeVote> votes = new List<JudgeVote>();
            List<string?> models = (report.Judges ?? new List<ReportJudge>()).Select(j => (string?)j.Model).Append(report.Judge?.Model).Where(m => !String.IsNullOrWhiteSpace(m)).Distinct().ToList();
            // With several judges, the report does not say which one judged a check.
            string? model = models.Count == 1 ? models[0] : null;
            TranscriptRows rows = new TranscriptRows(run, payloads, stored);
            foreach (CaseResult c in report.Cases)
            {
                RunCase row = new RunCase
                {
                    Id = ResultIds.Case(run.Id, c.CaseId), TenantId = run.TenantId, RunId = run.Id, Position = cases.Count, CaseKey = c.CaseId, CaseName = c.Name, Template = c.Template, Dimension = c.Dimension, SubDimension = c.SubDimension,
                    Kind = Lower(c.Kind), Variant = c.Variant, ParaphraseIndex = c.ParaphraseIndex, Parameters = c.Parameters, Status = StatusOf(c), Reason = c.Reason, Score = c.Score, PassAll = c.PassAll, PassAny = c.PassAny,
                    TrialCount = c.Trials.Count, CompletedTrials = c.Trials.Count(t => t.Status == TrialStatusEnum.Graded || t.Status == TrialStatusEnum.Error), ErrorCount = c.Trials.Count(t => t.Status == TrialStatusEnum.Error), TruncatedTrials = c.Trials.Count(t => t.Truncated), PromptTooLong = c.PromptTooLong, DurationMs = c.Trials.Sum(t => t.DurationMs), InputTokens = c.Trials.Sum(t => (long)(t.Usage?.InputTokens ?? 0)), OutputTokens = c.Trials.Sum(t => (long)(t.Usage?.OutputTokens ?? 0))
                };
                cases.Add(row);
                HashSet<int> numbers = new HashSet<int>();
                foreach (TrialResult t in c.Trials)
                {
                    if (!numbers.Add(t.Trial)) throw new ServerException(ErrorCodes.ReportInvalid, "The case " + c.CaseId + " has two trials with the number " + t.Trial + ".");
                    string id = ResultIds.Trial(run.Id, c.CaseId, t.Trial);
                    // Timing comes from telemetry, which arrives before the report.
                    Trial trial = timed.GetValueOrDefault(id) ?? new Trial { Id = id, TenantId = run.TenantId, RunId = run.Id, Missing = Trial.TimesNotRecorded() };
                    trial.Position = trials.Count;
                    trial.CaseId = row.Id;
                    trial.CaseKey = c.CaseId;
                    trial.CaseName = c.Name;
                    trial.Template = c.Template;
                    trial.Dimension = c.Dimension;
                    trial.SubDimension = c.SubDimension;
                    trial.TrialNumber = t.Trial;
                    trial.Status = Lower(t.Status.ToString());
                    trial.Score = t.Score;
                    trial.DurationMs = t.DurationMs;
                    trial.InputTokens = t.Usage?.InputTokens ?? 0;
                    trial.OutputTokens = t.Usage?.OutputTokens ?? 0;
                    trial.Requests = t.Requests;
                    trial.Retries = t.Retries;
                    trial.Error = t.Error;
                    trial.ErrorClass = t.Status == TrialStatusEnum.Error ? trial.ErrorClass ?? "unknown" : null;
                    trial.ChecksTotal = t.Checks.Count(k => k.Required);
                    trial.ChecksPassed = t.Checks.Count(k => k.Required && k.Status == CheckStatusEnum.Passed);
                    TranscriptRecord? transcript = t.TranscriptRef == null ? null : report.Transcripts.GetValueOrDefault(t.TranscriptRef);
                    trial.HasTranscript = transcript != null;
                    trials.Add(trial);
                    for (int i = 0; i < t.Checks.Count; i++)
                    {
                        CheckResult k = t.Checks[i];
                        // What was expected and observed, and how long it took, is only in the telemetry.
                        Check? before = stored.TakeCheck(id, k.Id);
                        string checkId = before?.Id ?? ResultIds.Check(id, k.Id, i);
                        if (!stored.HasVotes(id)) votes.AddRange(VotesOf(run, id, checkId, model, k));
                        checks.Add(new Check
                        {
                            Id = checkId, Expected = before?.Expected, Observed = before?.Observed, DurationMs = before?.DurationMs, TenantId = run.TenantId, RunId = run.Id, Position = checks.Count, TrialId = id, CaseId = row.Id, Template = c.Template, Dimension = c.Dimension, SubDimension = c.SubDimension,
                            CheckKey = String.IsNullOrWhiteSpace(k.Id) ? "check" + (i + 1) : k.Id, Status = Lower(k.Status.ToString()), Grader = k.GradedBy, Judged = k.Judged, Required = k.Required, GroupName = k.Group, Confidence = k.Confidence, Answered = k.Answered, Evidence = k.Evidence
                        });
                    }
                    if (transcript != null) await rows.AddAsync(id, transcript.Transcript, token).ConfigureAwait(false);
                }
            }
            // Tasks of packs are not in the report's cases. Without their trials, commands and requests would belong to nothing.
            foreach (Trial task in timed.Values.Where(PackRows.IsTask).OrderBy(t => t.Position).ThenBy(t => t.Id, StringComparer.Ordinal))
            {
                task.Position = trials.Count;
                trials.Add(task);
                foreach (Check check in stored.ChecksOf(task.Id))
                {
                    check.Position = checks.Count;
                    checks.Add(check);
                }
            }
            // First, because it removes the checks of trials that ran again.
            rows.AddTo(batch);
            batch.Add(cases).Add(trials).Add(checks).Add(votes);
            DimensionRows dimensions = DimensionRows.From(run, report.Dimensions, cases);
            batch.Add(dimensions.Dimensions).Add(dimensions.SubDimensions);
        }

        private static List<JudgeVote> VotesOf(Run run, string trialId, string checkId, string? model, CheckResult check)
        {
            List<JudgeVote> ret = new List<JudgeVote>();
            if (check.Votes != null && check.Votes.Count > 0)
            {
                foreach (Judging.JudgeVote vote in check.Votes) ret.Add(new JudgeVote { VoteNumber = ret.Count + 1, Passed = vote.Passed, Evidence = vote.Evidence ?? vote.Error, Agreement = check.VoteAgreement });
            }
            // A report before 1.1, and a check with a single vote, has only the verdict.
            else if (check.Judged && check.Status != CheckStatusEnum.NotGraded) ret.Add(new JudgeVote { VoteNumber = 1, Passed = check.Status == CheckStatusEnum.Passed, Evidence = check.Evidence });
            foreach (JudgeVote vote in ret)
            {
                vote.Id = ResultIds.Vote(checkId, vote.VoteNumber);
                vote.TenantId = run.TenantId;
                vote.RunId = run.Id;
                vote.TrialId = trialId;
                vote.CheckId = checkId;
                vote.JudgeModel = model;
            }
            return ret;
        }

        private sealed class TranscriptRows
        {
            private readonly Run _Run;
            private readonly PayloadBatch _Payloads;
            private readonly StoredTrace _Stored;
            private readonly List<string> _Replaced = new List<string>();
            private readonly List<TrialSession> _KnownSessions = new List<TrialSession>();
            private readonly List<FileChange> _KnownFiles = new List<FileChange>();
            private readonly List<TrialSession> _Sessions = new List<TrialSession>();
            private readonly List<Turn> _Turns = new List<Turn>();
            private readonly List<ToolCallRecord> _Calls = new List<ToolCallRecord>();
            private readonly List<WorkspaceCommand> _Commands = new List<WorkspaceCommand>();
            private readonly List<FileChange> _Files = new List<FileChange>();

            internal TranscriptRows(Run run, PayloadBatch payloads, StoredTrace stored)
            {
                _Stored = Require.NotNull(stored, nameof(stored));
                _Run = Require.NotNull(run, nameof(run));
                _Payloads = Require.NotNull(payloads, nameof(payloads));
            }

            internal void AddTo(WriteBatch batch)
            {
                Require.NotNull(batch, nameof(batch));
                foreach (string trial in _Replaced) batch.DeleteTrace(trial);
                batch.Save(_KnownSessions).Save(_KnownFiles).Add(_Sessions).Add(_Turns).Add(_Calls).Add(_Commands).Add(_Files);
            }

            internal async Task AddAsync(string trialId, TrialTranscript transcript, CancellationToken token)
            {
                IReadOnlyList<TrialSession> known = _Stored.SessionsOf(trialId);
                if (known.Count > 0)
                {
                    List<string> payloads = transcript.Sessions.ConvertAll(s => _Payloads.IdOfText(ServerJson.Serialize(s)));
                    // The same conversation as after the last attempt of the run.
                    if (known.Count == payloads.Count && known.All(s => s.TranscriptPayloadId != null && payloads[Math.Min(s.SessionIndex, payloads.Count - 1)] == s.TranscriptPayloadId)) return;
                    if (known.All(s => s.TranscriptPayloadId == null))
                    {
                        await MergeAsync(trialId, known, transcript, token).ConfigureAwait(false);
                        return;
                    }
                    _Replaced.Add(trialId);
                }
                Dictionary<string, int> seen = new Dictionary<string, int>();
                int calls = 0;
                int commands = 0;
                int files = 0;
                for (int index = 0; index < transcript.Sessions.Count; index++)
                {
                    SessionTranscript s = transcript.Sessions[index];
                    TrialSession session = new TrialSession { TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionIndex = index, MessageCount = s.Messages.Count, TurnCount = s.TurnResponses.Count, ToolCallCount = s.ToolCalls.Count, MalformedCalls = s.MalformedCalls, IterationLimitReached = s.IterationLimitReached };
                    session.TranscriptPayloadId = await _Payloads.AddAsync(ServerJson.Serialize(s), "application/json", "content", "trialSession", session.Id, "transcript", token).ConfigureAwait(false);
                    _Sessions.Add(session);
                    List<string> prompts = s.Messages.Where(m => m.Role == Cases.MessageRoleEnum.User).Select(m => m.Content).ToList();
                    for (int turn = 0; turn < s.TurnResponses.Count; turn++)
                    {
                        string? input = turn < prompts.Count ? prompts[turn] : null;
                        string output = s.TurnResponses[turn] ?? "";
                        Turn row = new Turn { TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionId = session.Id, TurnIndex = turn, InputChars = input?.Length ?? 0, OutputChars = output.Length, ToolSteps = s.ToolCalls.Where(c => c.Turn == turn).Select(c => c.Step).Distinct().Count(), IterationLimitReached = s.IterationLimitReached && turn == s.TurnResponses.Count - 1 };
                        row.InputPayloadId = await _Payloads.AddAsync(input, "text/plain", "content", "turn", row.Id, "input", token).ConfigureAwait(false);
                        row.OutputPayloadId = await _Payloads.AddAsync(output, "text/plain", "content", "turn", row.Id, "output", token).ConfigureAwait(false);
                        _Turns.Add(row);
                    }
                    foreach (Waffle.Execution.ToolCallRecord c in s.ToolCalls)
                    {
                        string key = c.Name + "\n" + c.ArgumentsJson;
                        int repeated = seen.GetValueOrDefault(key);
                        seen[key] = repeated + 1;
                        ToolCallRecord row = new ToolCallRecord
                        {
                            TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionId = session.Id, TurnIndex = c.Turn, Step = c.Step, Position = calls++, Name = String.IsNullOrWhiteSpace(c.Name) ? "unknown" : c.Name,
                            ArgumentsPreview = Preview(c.ArgumentsJson), ResultPreview = Preview(c.Result), ResultBytes = Encoding.UTF8.GetByteCount(c.Result ?? ""), IsError = c.IsError, Malformed = c.Malformed, ExitCode = c.ExitCode, RepeatedCount = repeated
                        };
                        row.ArgumentsPayloadId = await _Payloads.AddAsync(c.ArgumentsJson, "application/json", "content", "toolCall", row.Id, "arguments", token).ConfigureAwait(false);
                        row.ResultPayloadId = await _Payloads.AddAsync(c.Result, "text/plain", "content", "toolCall", row.Id, "result", token).ConfigureAwait(false);
                        _Calls.Add(row);
                    }
                    foreach (string line in s.CommandLog.Where(l => !String.IsNullOrWhiteSpace(l)))
                    {
                        // The log holds whole command lines. Splitting them could misread quotes, so the rest stays one argument.
                        string[] parts = line.Trim().Split(' ', 2);
                        _Commands.Add(new WorkspaceCommand { TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, Position = commands++, Executable = parts[0], Arguments = parts.Skip(1).ToList() });
                    }
                    files = await AddFilesAsync(trialId, session.Id, s, files, token).ConfigureAwait(false);
                }
            }

            // The telemetry has the rows with their timing. The transcript adds the conversation and the text of the files.
            private async Task MergeAsync(string trialId, IReadOnlyList<TrialSession> known, TrialTranscript transcript, CancellationToken token)
            {
                foreach (TrialSession session in known.Where(s => s.SessionIndex < transcript.Sessions.Count))
                {
                    SessionTranscript s = transcript.Sessions[session.SessionIndex];
                    session.MessageCount = s.Messages.Count;
                    session.TurnCount = s.TurnResponses.Count;
                    session.ToolCallCount = s.ToolCalls.Count;
                    session.MalformedCalls = s.MalformedCalls;
                    session.IterationLimitReached = s.IterationLimitReached;
                    session.TranscriptPayloadId = await _Payloads.AddAsync(ServerJson.Serialize(s), "application/json", "content", "trialSession", session.Id, "transcript", token).ConfigureAwait(false);
                    _KnownSessions.Add(session);
                    foreach (FileChange file in _Stored.FilesOf(trialId).Where(f => f.SessionId == session.Id))
                    {
                        file.BeforePayloadId = await _Payloads.AddAsync(s.FilesBefore?.GetValueOrDefault(file.Path), "text/plain", "content", "fileChange", file.Id, "before", token).ConfigureAwait(false);
                        file.AfterPayloadId = file.Operation == "deleted" ? null : await _Payloads.AddAsync(s.FilesAfter?.GetValueOrDefault(file.Path), "text/plain", "content", "fileChange", file.Id, "after", token).ConfigureAwait(false);
                        if (file.DiffPayloadId == null) await AddDiffAsync(file, s.FilesBefore?.GetValueOrDefault(file.Path), s.FilesAfter?.GetValueOrDefault(file.Path), token).ConfigureAwait(false);
                        _KnownFiles.Add(file);
                    }
                }
            }

            private async Task AddDiffAsync(FileChange file, string? before, string? after, CancellationToken token)
            {
                FileChangeTelemetry? change = FileChangeMapper.FromText(Single(file.Path, before), Single(file.Path, after)).FirstOrDefault();
                if (change == null) return;
                file.LinesAdded = (int?)Math.Min(change.LinesAdded ?? 0, Int32.MaxValue);
                file.LinesRemoved = (int?)Math.Min(change.LinesRemoved ?? 0, Int32.MaxValue);
                file.DiffPayloadId = await _Payloads.AddAsync(change.Diff, "text/plain", "content", "fileChange", file.Id, "diff", token).ConfigureAwait(false);
            }

            private static Dictionary<string, string>? Single(string path, string? text)
            {
                return text == null ? null : new Dictionary<string, string> { { path, text } };
            }

            private static string? Preview(string? text)
            {
                return text != null && text.Length > _Preview ? text.Substring(0, _Preview) : text;
            }

            private static int? Lines(string? text)
            {
                return text == null ? null : text.Length < 1 ? 0 : text.Count(c => c == '\n') + (text.EndsWith('\n') ? 0 : 1);
            }

            private static string LineEndings(string text)
            {
                int crlf = 0;
                int lf = 0;
                for (int i = 0; i < text.Length; i++)
                {
                    if (text[i] != '\n') continue;
                    if (i > 0 && text[i - 1] == '\r') crlf++;
                    else lf++;
                }
                return crlf > 0 && lf > 0 ? "mixed" : crlf > 0 ? "crlf" : lf > 0 ? "lf" : "none";
            }

            private async Task<int> AddFilesAsync(string trialId, string sessionId, SessionTranscript s, int position, CancellationToken token)
            {
                Dictionary<string, string> before = s.FilesBefore ?? new Dictionary<string, string>();
                Dictionary<string, string> after = s.FilesAfter ?? before;
                foreach (string path in before.Keys.Union(after.Keys).Where(p => !String.IsNullOrWhiteSpace(p)).OrderBy(p => p, StringComparer.Ordinal))
                {
                    string? old = before.GetValueOrDefault(path);
                    string? now = after.GetValueOrDefault(path);
                    if (String.Equals(old, now, StringComparison.Ordinal)) continue;
                    string text = now ?? old!;
                    FileChange row = new FileChange
                    {
                        TenantId = _Run.TenantId, RunId = _Run.Id, TrialId = trialId, SessionId = sessionId, Position = position++, Path = path, Operation = old == null ? "created" : now == null ? "deleted" : "modified",
                        SizeBefore = old == null ? null : Encoding.UTF8.GetByteCount(old), SizeAfter = now == null ? null : Encoding.UTF8.GetByteCount(now),
                        HashBefore = old == null ? null : FileSet.HashOf(Encoding.UTF8.GetBytes(old)), HashAfter = now == null ? null : FileSet.HashOf(Encoding.UTF8.GetBytes(now)),
                        LinesBefore = Lines(old), LinesAfter = Lines(now), ByteOrderMark = text.StartsWith('\uFEFF'), LineEndings = LineEndings(text)
                    };
                    row.BeforePayloadId = await _Payloads.AddAsync(old, "text/plain", "content", "fileChange", row.Id, "before", token).ConfigureAwait(false);
                    row.AfterPayloadId = await _Payloads.AddAsync(now, "text/plain", "content", "fileChange", row.Id, "after", token).ConfigureAwait(false);
                    await AddDiffAsync(row, old, now, token).ConfigureAwait(false);
                    _Files.Add(row);
                }
                return position;
            }
        }
    }
}

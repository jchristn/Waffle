namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Reporting;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Services;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Makes the offer of a run.
    /// </summary>
    public static class RunnerOfferBuilder
    {
        /// <summary>
        /// Why no runner can do a run, whatever its policy allows.
        /// </summary>
        /// <param name="namedJudges">Judges the profile names, at least 0.</param>
        /// <returns><c>judgesUnsupported</c>, or null when nothing is in the way.</returns>
        public static string? Blocker(int namedJudges)
        {
            // An offer carries one judge, without a name.
            return Require.Range(namedJudges, 0, Int32.MaxValue, nameof(namedJudges)) > 0 ? "judgesUnsupported" : null;
        }

        /// <summary>
        /// Build the offer. It can hold keys, so never log it.
        /// </summary>
        /// <param name="execution">Execution.</param>
        /// <param name="subjects">Gives keys and addresses.</param>
        /// <param name="packs">Packs of the run.</param>
        /// <param name="epoch">Number of the lease.</param>
        /// <param name="spent">What parts of the run that were given up used. Only its earlier part counts.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Offer.</returns>
        public static async Task<RunnerRunOffer> BuildAsync(RunExecution execution, SubjectService subjects, IReadOnlyList<RunnerPackRef> packs, int epoch, Run spent, CancellationToken token = default)
        {
            Require.NotNull(execution, nameof(execution));
            Require.NotNull(subjects, nameof(subjects));
            Require.NotNull(packs, nameof(packs));
            Require.NotNull(spent, nameof(spent));
            Require.Range(epoch, 1, Int32.MaxValue, nameof(epoch));
            return await BuildAsync(execution, subjects, packs, epoch, spent, await RunnerSuiteFiles.ReadAsync(execution.Suites, false, token).ConfigureAwait(false), token).ConfigureAwait(false);
        }

        internal static async Task<RunnerRunOffer> BuildAsync(RunExecution execution, SubjectService subjects, IReadOnlyList<RunnerPackRef> packs, int epoch, Run spent, RunnerSuiteFiles suites, CancellationToken token)
        {
            Require.NotNull(execution, nameof(execution));
            Require.NotNull(subjects, nameof(subjects));
            Require.NotNull(packs, nameof(packs));
            Require.NotNull(spent, nameof(spent));
            Require.NotNull(suites, nameof(suites));
            Subject subject = execution.Subject ?? throw new InvalidOperationException("The run has no subject.");
            Run run = execution.Run;
            RunnerRunOffer ret = new RunnerRunOffer
            {
                CorrelationId = Guid.NewGuid().ToString("N"),
                RunId = run.Id,
                Group = run.TenantId,
                LeaseEpoch = Require.Range(epoch, 1, Int32.MaxValue, nameof(epoch)),
                Subject = await SubjectAsync(subject, subjects, token).ConfigureAwait(false),
                Settings = Settings(execution, subject, spent),
                Profile = PerformanceStep.IsOn(execution.Profile) ? JsonDocument.Parse(RunProfileJson.Serialize(PerformanceStep.ForRunner(execution.Profile, execution.Settings)!, false)).RootElement.Clone() : execution.Request?.Profile,
                Packs = packs.ToList(),
                TelemetryLevel = Enum.TryParse(run.TelemetryLevel, true, out RunnerTelemetryLevelEnum level) ? level : RunnerTelemetryLevelEnum.Standard,
                CaptureContent = run.CaptureContent
            };
            if (execution.Judge != null && execution.JudgeSubject != null) ret.Judge = new RunnerJudge { Subject = await SubjectAsync(execution.JudgeSubject, subjects, token).ConfigureAwait(false), Family = execution.Judge.Family, Kappa = execution.Judge.Kappa, InputPerMillionTokens = execution.JudgeSubject.InputPricePerMillionTokens, OutputPerMillionTokens = execution.JudgeSubject.OutputPricePerMillionTokens };
            suites.AddTo(ret.Settings);
            return ret;
        }

        /// <summary>
        /// A subject as runners know it.
        /// </summary>
        /// <param name="subject">Subject.</param>
        /// <param name="subjects">Gives the key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Subject, with its key when the server holds one.</returns>
        public static async Task<RunnerSubject> SubjectAsync(Subject subject, SubjectService subjects, CancellationToken token = default)
        {
            Require.NotNull(subject, nameof(subject));
            Require.NotNull(subjects, nameof(subjects));
            RunnerSubject ret = new RunnerSubject { Access = Enum.Parse<RunnerAccessEnum>(subject.Access.ToString()), Model = subject.Model, TimeoutSeconds = subject.TimeoutSeconds, EnableTools = subject.EnableTools, Harness = subject.Harness, Command = subject.Command };
            if (subject.Access != SubjectAccessEnum.Api) return ret;
            SubjectSpec spec = await subjects.BuildSpecAsync(subject, token).ConfigureAwait(false);
            ret.Provider = spec.Provider;
            ret.Endpoint = spec.Endpoint;
            ret.Auth = spec.Auth;
            ret.AuthHeader = spec.AuthHeader;
            if (subject.KeyReference != null) ret.ApiKeyRef = subject.KeyReference;
            else ret.ApiKey = spec.ApiKey;
            ret.Headers = spec.Headers.Select(Header).ToList();
            return ret;
        }

        private static RunnerHeader Header(string line)
        {
            int at = line.IndexOf(':', StringComparison.Ordinal);
            return new RunnerHeader { Name = line.Substring(0, at), Value = line.Substring(at + 1).Trim() };
        }

        private static RunnerRunSettings Settings(RunExecution execution, Subject subject, Run spent)
        {
            Run run = execution.Run;
            RunnerRunSettings ret = new RunnerRunSettings
            {
                Dimensions = run.Selection.Select(i => i == "all" ? "full" : i).ToList(), InputPerMillionTokens = subject.InputPricePerMillionTokens, OutputPerMillionTokens = subject.OutputPricePerMillionTokens,
                Transcripts = ServerRunExecutor.Retention(run), Label = run.Name.Length > 256 ? run.Name.Substring(0, 256) : run.Name
            };
            RunSettings? s = execution.Settings;
            if (s == null) return ret;
            ret.Variants = s.Variants;
            ret.Trials = s.Trials;
            ret.Seed = s.Seed;
            ret.Temperature = s.Temperature;
            ret.TopP = s.TopP;
            ret.MaxTokens = s.MaxTokens;
            ret.ReasoningEffort = s.ReasoningEffort;
            ret.SamplingSeed = s.SamplingSeed;
            if (s.ToolMode != null) ret.ToolMode = Enum.Parse<ToolModeEnum>(s.ToolMode, true);
            ret.MaxContextTokens = s.MaxContextTokens;
            ret.Concurrency = s.Concurrency;
            ret.RequestsPerMinute = s.RequestsPerMinute;
            ret.MaxRetries = s.MaxRetries;
            ret.RetryBaseDelayMs = s.RetryBaseDelayMs;
            ret.MaxToolIterations = s.MaxToolIterations;
            ret.MaxErrorRate = s.MaxErrorRate;
            ret.StopAfterIdenticalErrors = s.StopAfterIdenticalErrors;
            ret.MinCases = s.MinCases;
            ret.MinCasesPerSubDimension = s.MinCasesPerSubDimension;
            ret.MaxVariantsPerTemplate = s.MaxVariantsPerTemplate;
            ret.AttemptTimeoutSeconds = s.AttemptTimeoutSeconds;
            ret.FirstOutputTimeoutSeconds = s.FirstOutputTimeoutSeconds;
            ret.IdleTimeoutSeconds = s.IdleTimeoutSeconds;
            ret.TrialTimeoutSeconds = s.TrialTimeoutSeconds;
            ret.StepTimeoutSeconds = s.StepTimeoutSeconds;
            ret.RunTimeoutSeconds = s.RunTimeoutSeconds;
            ret.PauseBetweenTrialsMs = s.PauseBetweenTrialsMs;
            ret.Votes = s.Votes;
            ret.VotePolicy = s.VotePolicy;
            ret.OnTrialTimeout = s.OnTrialTimeout;
            if (s.Streaming != null) ret.Streaming = Enum.Parse<StreamingModeEnum>(s.Streaming, true);
            // At least the smallest limit, because none at all would mean that there is no limit.
            ret.LimitsIncludeJudge = s.Limits?.IncludeJudge;
            bool judge = RunProfileResolver.Resolve(execution.Profile, s, RunStepEnum.Behavior, null).Values.Limits?.IncludeJudge ?? true;
            // What the last part used is in the given record and not yet in that of the run, when it is given up.
            Run parts = run.Spent(spent.EarlierRequests > run.EarlierRequests || RunTotals.Sum(spent.EarlierInputTokens, spent.EarlierOutputTokens) > RunTotals.Sum(run.EarlierInputTokens, run.EarlierOutputTokens));
            Run own = judge ? spent : parts;
            long requests = judge ? own.EarlierRequests : own.TotalRequestsWithoutJudge;
            long tokens = judge ? own.TotalTokens : own.TotalTokensWithoutJudge;
            // The price of a judge can be unknown. What the tested model cost counts all the same.
            decimal cost = (judge ? own.EarlierCostUsd : null) ?? parts.EarlierCostWithoutJudgeUsd ?? 0;
            if (s.Limits?.MaxRequests != null) ret.MaxRequests = Math.Max(1, s.Limits.MaxRequests.Value - requests);
            if (s.Limits?.MaxTokens != null) ret.MaxTokensTotal = Math.Max(1, s.Limits.MaxTokens.Value - tokens);
            if (s.Limits?.MaxCostUsd != null) ret.MaxCostUsd = Math.Max(0.000001m, s.Limits.MaxCostUsd.Value - cost);
            return ret;
        }
    }
}

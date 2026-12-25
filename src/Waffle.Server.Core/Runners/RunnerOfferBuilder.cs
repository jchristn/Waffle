namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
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
        /// <param name="settings">Settings of the request, or null.</param>
        /// <param name="namedJudges">Judges the profile names.</param>
        /// <returns><c>judgesUnsupported</c>, <c>settingsUnsupported</c>, or null when nothing is in the way.</returns>
        public static string? Blocker(RunSettings? settings, int namedJudges)
        {
            Require.Range(namedJudges, 0, Int32.MaxValue, nameof(namedJudges));
            if (namedJudges > 0) return "judgesUnsupported";
            return settings != null && Unsupported(settings) ? "settingsUnsupported" : null;
        }

        /// <summary>
        /// Build the offer. It can hold keys, so never log it.
        /// </summary>
        /// <param name="execution">Execution.</param>
        /// <param name="subjects">Gives keys and addresses.</param>
        /// <param name="packs">Packs of the run.</param>
        /// <param name="epoch">Number of the lease.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Offer.</returns>
        public static async Task<RunnerRunOffer> BuildAsync(RunExecution execution, SubjectService subjects, IReadOnlyList<Pack> packs, int epoch, CancellationToken token = default)
        {
            Require.NotNull(execution, nameof(execution));
            Require.NotNull(subjects, nameof(subjects));
            Require.NotNull(packs, nameof(packs));
            Subject subject = execution.Subject ?? throw new InvalidOperationException("The run has no subject.");
            Run run = execution.Run;
            RunnerRunOffer ret = new RunnerRunOffer
            {
                CorrelationId = Guid.NewGuid().ToString("N"),
                RunId = run.Id,
                LeaseEpoch = Require.Range(epoch, 1, Int32.MaxValue, nameof(epoch)),
                Subject = await SubjectAsync(subject, subjects, token).ConfigureAwait(false),
                Settings = Settings(execution, subject),
                Profile = execution.Request?.Profile,
                Packs = packs.Select(p => new RunnerPackRef { Name = p.Name, Sha256 = p.Hash }).ToList(),
                TelemetryLevel = Enum.TryParse(run.TelemetryLevel, true, out RunnerTelemetryLevelEnum level) ? level : RunnerTelemetryLevelEnum.Standard,
                CaptureContent = run.CaptureContent
            };
            if (execution.Judge != null && execution.JudgeSubject != null) ret.Judge = new RunnerJudge { Subject = await SubjectAsync(execution.JudgeSubject, subjects, token).ConfigureAwait(false), Family = execution.Judge.Family, Kappa = execution.Judge.Kappa };
            foreach (ISuiteSource source in execution.Suites)
                foreach (SuiteDocument file in await source.ReadAllAsync(token).ConfigureAwait(false)) ret.Settings.Suites.Add(new RunnerSuiteFile { Name = file.Path, Content = file.Content });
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
            ret.Headers = subject.Headers.Select(h => new RunnerHeader { Name = h.Key, Value = h.Value }).ToList();
            return ret;
        }

        private static bool Unsupported(RunSettings s)
        {
            return s.MinCases != null || s.MinCasesPerSubDimension != null || s.MaxVariantsPerTemplate != null || s.Streaming != null || s.PauseBetweenTrialsMs != null || s.AttemptTimeoutSeconds != null || s.FirstOutputTimeoutSeconds != null
                || s.IdleTimeoutSeconds != null || s.TrialTimeoutSeconds != null || s.StepTimeoutSeconds != null || s.RunTimeoutSeconds != null || s.OnTrialTimeout != null || s.Votes != null || s.VotePolicy != null || s.Limits?.MaxRequests != null;
        }

        private static RunnerRunSettings Settings(RunExecution execution, Subject subject)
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
            ret.MaxTokensTotal = s.Limits?.MaxTokens;
            ret.MaxCostUsd = s.Limits?.MaxCostUsd;
            return ret;
        }
    }
}

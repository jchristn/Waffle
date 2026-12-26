namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Configuration;
    using Waffle.Server.Core.Models;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Turns what a run stores into a request for the evaluator. The plan and the run use it, so a plan counts exactly
    /// what the run will do.
    /// </summary>
    public static class EvaluationRequestBuilder
    {
        /// <summary>
        /// Build a request without subject, judge and journal. Only settings that were given are set, because the evaluator
        /// lets a value of the request win over the profile.
        /// </summary>
        /// <param name="selection">Selected dimensions, sub-dimensions, templates or groups. `all` selects every dimension.</param>
        /// <param name="profile">Profile, or null.</param>
        /// <param name="settings">Settings of the run that win over the profile, or null.</param>
        /// <param name="suites">Own suites of the run.</param>
        /// <param name="subject">Subject, whose prices are used.</param>
        /// <returns>Request.</returns>
        public static EvaluationRequest Build(IReadOnlyList<string> selection, RunProfile? profile, RunSettings? settings, IReadOnlyList<ISuiteSource> suites, Subject subject)
        {
            Require.NotNull(selection, nameof(selection));
            Require.NotNull(suites, nameof(suites));
            Require.NotNull(subject, nameof(subject));
            EvaluationRequest ret = new EvaluationRequest
            {
                // `all` is the server's word for the library's group `full`.
                Dimensions = selection.Select(i => i == "all" ? "full" : i).ToList(),
                Profile = profile
            };
            ret.SuiteSources.AddRange(suites);
            ret.Pricing.InputPerMillionTokens = subject.InputPricePerMillionTokens;
            ret.Pricing.OutputPerMillionTokens = subject.OutputPricePerMillionTokens;
            if (settings == null) return ret;

            if (settings.Seed != null) ret.Seed = settings.Seed;
            if (settings.Trials != null) ret.Trials = settings.Trials.Value;
            if (settings.Variants != null) ret.Variants = settings.Variants;
            if (settings.MinCases != null) ret.Targets.MinPerDimension = settings.MinCases.Value;
            if (settings.MinCasesPerSubDimension != null) ret.Targets.MinPerSubDimension = settings.MinCasesPerSubDimension.Value;
            if (settings.MaxVariantsPerTemplate != null) ret.Targets.MaxVariantsPerTemplate = settings.MaxVariantsPerTemplate.Value;
            if (settings.ToolMode != null) ret.ToolMode = Parse<ToolModeEnum>(settings.ToolMode, "toolMode");
            if (settings.Streaming != null) ret.Streaming = Parse<StreamingModeEnum>(settings.Streaming, "streaming");
            if (settings.MaxContextTokens != null) ret.MaxContextTokens = settings.MaxContextTokens.Value;
            if (settings.MaxToolIterations != null) ret.MaxToolIterations = settings.MaxToolIterations.Value;
            if (settings.Concurrency != null) ret.Concurrency = settings.Concurrency.Value;
            if (settings.RequestsPerMinute != null) ret.RequestsPerMinute = settings.RequestsPerMinute;
            if (settings.PauseBetweenTrialsMs != null) ret.PauseBetweenTrialsMs = settings.PauseBetweenTrialsMs;
            if (settings.MaxRetries != null) ret.MaxRetries = settings.MaxRetries.Value;
            if (settings.RetryBaseDelayMs != null) ret.RetryBaseDelayMs = settings.RetryBaseDelayMs.Value;
            if (settings.MaxErrorRate != null) ret.MaxErrorRate = settings.MaxErrorRate.Value;
            if (settings.StopAfterIdenticalErrors != null) ret.StopAfterIdenticalErrors = settings.StopAfterIdenticalErrors.Value;
            if (settings.AttemptTimeoutSeconds != null) ret.AttemptTimeoutSeconds = settings.AttemptTimeoutSeconds;
            if (settings.FirstOutputTimeoutSeconds != null) ret.FirstOutputTimeoutSeconds = settings.FirstOutputTimeoutSeconds;
            if (settings.IdleTimeoutSeconds != null) ret.IdleTimeoutSeconds = settings.IdleTimeoutSeconds;
            if (settings.TrialTimeoutSeconds != null) ret.TrialTimeoutSeconds = settings.TrialTimeoutSeconds;
            if (settings.StepTimeoutSeconds != null) ret.StepTimeoutSeconds = settings.StepTimeoutSeconds;
            if (settings.RunTimeoutSeconds != null) ret.RunTimeoutSeconds = settings.RunTimeoutSeconds;
            if (settings.OnTrialTimeout != null) ret.OnTrialTimeout = settings.OnTrialTimeout;
            if (settings.Votes != null) ret.Votes = settings.Votes;
            if (settings.VotePolicy != null) ret.VotePolicy = settings.VotePolicy;
            ret.Sampling.Temperature = settings.Temperature;
            ret.Sampling.TopP = settings.TopP;
            ret.Sampling.MaxTokens = settings.MaxTokens;
            ret.Sampling.ReasoningEffort = settings.ReasoningEffort;
            ret.Sampling.Seed = settings.SamplingSeed;
            if (settings.Limits?.MaxTokens != null) ret.MaxTokensTotal = settings.Limits.MaxTokens;
            if (settings.Limits?.MaxCostUsd != null) ret.MaxCostUsd = settings.Limits.MaxCostUsd;
            if (settings.Limits?.MaxRequests != null) ret.MaxRequests = settings.Limits.MaxRequests;
            if (settings.Limits?.IncludeJudge != null) ret.LimitsIncludeJudge = settings.Limits.IncludeJudge;
            return ret;
        }

        private static T Parse<T>(string value, string name) where T : struct, Enum
        {
            return Enum.TryParse(value, true, out T ret) && Enum.IsDefined(ret) ? ret : throw new Waffle.Exceptions.WaffleConfigurationException(name + " does not know the value '" + value + "'.");
        }
    }
}

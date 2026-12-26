namespace Waffle.Runner.Execution
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;
    using Waffle.Subjects;

    /// <summary>
    /// Turns the settings of an offer into an EvaluationRequest. The server's own executor should use it too, so that both
    /// run the same cases. A setting that the offer leaves out stays unset, so that a run profile can decide it. Thread safe.
    /// </summary>
    public static class RunnerRequestMapper
    {
        /// <summary>
        /// Build a request with the profile and run id of an offer, without a subject or judge.
        /// </summary>
        /// <param name="offer">Offer. Not null.</param>
        /// <returns>The request.</returns>
        /// <exception cref="ArgumentNullException">Offer is null.</exception>
        /// <exception cref="WaffleConfigurationException">A value is out of range, or the profile is invalid.</exception>
        public static EvaluationRequest ToRequest(RunnerRunOffer offer)
        {
            ArgumentNullException.ThrowIfNull(offer);
            EvaluationRequest r = ToRequest(offer.Settings);
            r.Profile = RunnerProfileReader.Read(offer);
            r.RunId = offer.RunId;
            return r;
        }

        /// <summary>
        /// Build a request without a subject or judge.
        /// </summary>
        /// <param name="settings">Settings. Not null.</param>
        /// <returns>The request.</returns>
        /// <exception cref="ArgumentNullException">Settings is null.</exception>
        /// <exception cref="WaffleConfigurationException">A value is out of range.</exception>
        public static EvaluationRequest ToRequest(RunnerRunSettings settings)
        {
            ArgumentNullException.ThrowIfNull(settings);
            EvaluationRequest r = new EvaluationRequest();
            if (settings.Dimensions.Count > 0) r.Dimensions = new List<string>(settings.Dimensions);
            if (settings.Depth != null)
            {
                r.Targets = CaseTargets.ForDepth(settings.Depth);
                r.Trials = CaseTargets.TrialsForDepth(settings.Depth);
            }
            r.Variants = settings.Variants;
            if (settings.Trials != null) r.Trials = settings.Trials.Value;
            r.Seed = settings.Seed;
            r.Sampling = new SamplingSettings
            {
                Temperature = settings.Temperature,
                TopP = settings.TopP,
                MaxTokens = settings.MaxTokens,
                ReasoningEffort = settings.ReasoningEffort,
                Seed = settings.SamplingSeed
            };
            // Reading a value of the request gives its default, and writing that back would override the profile.
            if (settings.ToolMode != null) r.ToolMode = settings.ToolMode.Value;
            if (settings.MaxContextTokens != null) r.MaxContextTokens = settings.MaxContextTokens.Value;
            if (settings.Concurrency != null) r.Concurrency = settings.Concurrency.Value;
            r.RequestsPerMinute = settings.RequestsPerMinute;
            if (settings.MaxRetries != null) r.MaxRetries = settings.MaxRetries.Value;
            if (settings.RetryBaseDelayMs != null) r.RetryBaseDelayMs = settings.RetryBaseDelayMs.Value;
            if (settings.MaxToolIterations != null) r.MaxToolIterations = settings.MaxToolIterations.Value;
            if (settings.MaxErrorRate != null) r.MaxErrorRate = settings.MaxErrorRate.Value;
            if (settings.StopAfterIdenticalErrors != null) r.StopAfterIdenticalErrors = settings.StopAfterIdenticalErrors.Value;
            if (settings.MinCases != null) r.Targets.MinPerDimension = settings.MinCases.Value;
            if (settings.MinCasesPerSubDimension != null) r.Targets.MinPerSubDimension = settings.MinCasesPerSubDimension.Value;
            if (settings.MaxVariantsPerTemplate != null) r.Targets.MaxVariantsPerTemplate = settings.MaxVariantsPerTemplate.Value;
            r.AttemptTimeoutSeconds = settings.AttemptTimeoutSeconds;
            r.FirstOutputTimeoutSeconds = settings.FirstOutputTimeoutSeconds;
            r.IdleTimeoutSeconds = settings.IdleTimeoutSeconds;
            r.TrialTimeoutSeconds = settings.TrialTimeoutSeconds;
            r.StepTimeoutSeconds = settings.StepTimeoutSeconds;
            r.RunTimeoutSeconds = settings.RunTimeoutSeconds;
            r.PauseBetweenTrialsMs = settings.PauseBetweenTrialsMs;
            r.Votes = settings.Votes;
            r.OnTrialTimeout = settings.OnTrialTimeout;
            r.VotePolicy = settings.VotePolicy;
            if (settings.Streaming != null) r.Streaming = settings.Streaming;
            r.MaxRequests = settings.MaxRequests;
            r.MaxTokensTotal = settings.MaxTokensTotal;
            r.MaxCostUsd = settings.MaxCostUsd;
            r.LimitsIncludeJudge = settings.LimitsIncludeJudge;
            r.Pricing = new PricingSettings { InputPerMillionTokens = settings.InputPerMillionTokens, OutputPerMillionTokens = settings.OutputPerMillionTokens };
            r.Transcripts = settings.Transcripts;
            r.RedactEndpoint = settings.RedactEndpoint;
            r.Label = settings.Label;
            r.IncludeBuiltInSuites = settings.IncludeBuiltInSuites;
            if (settings.Suites.Count > 0) r.SuiteSources.Add(new RunnerSuiteSource(settings.Suites));
            return r;
        }
    }
}

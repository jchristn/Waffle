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
    /// run the same cases. Thread safe.
    /// </summary>
    public static class RunnerRequestMapper
    {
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
            r.Trials = settings.Trials ?? r.Trials;
            r.Seed = settings.Seed;
            r.Sampling = new SamplingSettings
            {
                Temperature = settings.Temperature,
                TopP = settings.TopP,
                MaxTokens = settings.MaxTokens,
                ReasoningEffort = settings.ReasoningEffort,
                Seed = settings.SamplingSeed
            };
            r.ToolMode = settings.ToolMode;
            r.MaxContextTokens = settings.MaxContextTokens ?? r.MaxContextTokens;
            r.Concurrency = settings.Concurrency ?? r.Concurrency;
            r.RequestsPerMinute = settings.RequestsPerMinute;
            r.MaxRetries = settings.MaxRetries ?? r.MaxRetries;
            r.RetryBaseDelayMs = settings.RetryBaseDelayMs ?? r.RetryBaseDelayMs;
            r.MaxToolIterations = settings.MaxToolIterations ?? r.MaxToolIterations;
            r.MaxErrorRate = settings.MaxErrorRate ?? r.MaxErrorRate;
            r.StopAfterIdenticalErrors = settings.StopAfterIdenticalErrors ?? r.StopAfterIdenticalErrors;
            r.MaxTokensTotal = settings.MaxTokensTotal;
            r.MaxCostUsd = settings.MaxCostUsd;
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

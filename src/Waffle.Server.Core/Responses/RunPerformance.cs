namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// What the performance step of a run found out besides its statistics and samples.
    /// </summary>
    public class RunPerformance
    {
        private List<string> _IncompleteReasons = new List<string>();
        private List<string> _Warnings = new List<string>();
        private List<RunMessage> _Messages = new List<RunMessage>();
        private double _DurationMs = 0;
        private long _Requests = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _EstimatedCostUsd = null;
        private int? _RequestTimeoutSeconds = null;
        private int? _InactivityTimeoutSeconds = null;
        private int? _StallTimeoutSeconds = null;
        private int _TimeoutSamples = 0;
        private int? _ConfiguredContextTokens = null;
        private int? _ReportedContextTokens = null;
        private double? _CacheColdMedianMs = null;
        private double? _CacheWarmMedianMs = null;
        private List<RunReference> _SharedRuns = new List<RunReference>();
        private List<RunPerformanceWorkload> _Workloads = new List<RunPerformanceWorkload>();

        /// <summary>
        /// Whether the run has a result of the step. Without one, the other fields say nothing.
        /// </summary>
        public bool Measured { get; set; } = false;

        /// <summary>
        /// Whether everything planned was measured.
        /// </summary>
        public bool Complete { get; set; } = false;

        /// <summary>
        /// Why it is not complete, in English.
        /// </summary>
        public List<string> IncompleteReasons
        {
            get { return _IncompleteReasons; }
            set { _IncompleteReasons = Require.NoNulls(value); }
        }

        /// <summary>
        /// What to know when reading the numbers, in English.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Codes and values of the sentences in incompleteReasons, warnings, timeoutReason, contextReason and the reasons of the workloads, found by their text.
        /// Null becomes empty.
        /// </summary>
        public List<RunMessage> Messages
        {
            get { return _Messages; }
            set { _Messages = Require.NoNulls(value); }
        }

        /// <summary>
        /// When the step started, or null.
        /// </summary>
        public DateTime? StartedUtc { get; set; }

        /// <summary>
        /// Milliseconds the step took. Minimum 0.
        /// </summary>
        public double DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests of the step, warm-up and retries included. They are not part of the usage of the run. Minimum 0.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the step. Minimum 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the step. Minimum 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether some tokens were estimated.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Cost of the step in US dollars, or null without prices. Minimum 0.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Suggested limit for a whole request in seconds, or null. Minimum 0.
        /// </summary>
        public int? RequestTimeoutSeconds
        {
            get { return _RequestTimeoutSeconds; }
            set { _RequestTimeoutSeconds = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Suggested limit for silence in a streamed answer, in seconds, or null. Minimum 0.
        /// </summary>
        public int? InactivityTimeoutSeconds
        {
            get { return _InactivityTimeoutSeconds; }
            set { _InactivityTimeoutSeconds = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Silence in seconds after which work that uses the model counts as stuck, or null. Minimum 0.
        /// </summary>
        public int? StallTimeoutSeconds
        {
            get { return _StallTimeoutSeconds; }
            set { _StallTimeoutSeconds = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Measured requests behind the suggestions. Minimum 0.
        /// </summary>
        public int TimeoutSamples
        {
            get { return _TimeoutSamples; }
            set { _TimeoutSamples = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Why a suggestion is missing, in English, or null.
        /// </summary>
        public string? TimeoutReason { get; set; }

        /// <summary>
        /// Context size the run was set to, or null when it was not looked up. Minimum 0.
        /// </summary>
        public int? ConfiguredContextTokens
        {
            get { return _ConfiguredContextTokens; }
            set { _ConfiguredContextTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Context size the endpoint reports, or null. Minimum 0.
        /// </summary>
        public int? ReportedContextTokens
        {
            get { return _ReportedContextTokens; }
            set { _ReportedContextTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Where the endpoint reports it, or null.
        /// </summary>
        public string? ContextSource { get; set; }

        /// <summary>
        /// <c>notReported</c>, <c>equal</c>, <c>reportedSmaller</c> or <c>reportedLarger</c>, or null when it was not looked up.
        /// </summary>
        public string? ContextComparison { get; set; }

        /// <summary>
        /// Why the endpoint's context size is not known, in English, or null when it is known or was not looked up.
        /// </summary>
        public string? ContextReason { get; set; }

        /// <summary>
        /// Median time to the first output, or in total when the replies were not streamed, of new prompts, or null when the cache was not measured. Minimum 0.
        /// </summary>
        public double? CacheColdMedianMs
        {
            get { return _CacheColdMedianMs; }
            set { _CacheColdMedianMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Median time to the first output, or in total when the replies were not streamed, of repeated prompts, or null when the cache was not measured. Minimum 0.
        /// </summary>
        public double? CacheWarmMedianMs
        {
            get { return _CacheWarmMedianMs; }
            set { _CacheWarmMedianMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// What was measured.
        /// </summary>
        public List<RunPerformanceWorkload> Workloads
        {
            get { return _Workloads; }
            set { _Workloads = Require.NoNulls(value); }
        }

        /// <summary>
        /// Runs of the same tenant that used the host during the measurement and made it wait. Runs that were deleted are left out.
        /// Empty when there were none, and when the other work belongs to another tenant, which is never told. Never null.
        /// </summary>
        public List<RunReference> SharedRuns
        {
            get { return _SharedRuns; }
            set { _SharedRuns = Require.NoNulls(value); }
        }

        /// <summary>
        /// Whether error texts are left out because the caller may not read content.
        /// </summary>
        public bool ContentWithheld { get; set; } = false;
    }
}

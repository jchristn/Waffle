namespace Waffle.Execution
{
    using System;
    using Waffle.Configuration;

    /// <summary>
    /// What a limit leaves for a step after others have used part of it. Not thread safe.
    /// </summary>
    internal sealed class StepBudget
    {
        private long? _Tokens = null;
        private decimal? _CostUsd = null;
        private long? _Requests = null;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="limits">Limits, or null for none.</param>
        internal StepBudget(RunLimits? limits)
        {
            _Tokens = limits?.MaxTokens;
            _CostUsd = limits?.MaxCostUsd;
            _Requests = limits?.MaxRequests;
            CountsJudge = limits?.CountsJudge ?? true;
        }

        /// <summary>
        /// Whether what the judge used is taken away too.
        /// </summary>
        internal bool CountsJudge { get; }

        /// <summary>
        /// Whether nothing is left. A cost limit of exactly 0 still allows requests that cost nothing.
        /// </summary>
        internal bool Spent
        {
            get { return _Tokens < 1 || _CostUsd < 0 || _Requests < 1; }
        }

        /// <summary>
        /// The limits that are left, or null when there are none. Only valid while something is left.
        /// </summary>
        internal RunLimits? Limits
        {
            get
            {
                if (_Tokens == null && _CostUsd == null && _Requests == null) return null;
                return new RunLimits { MaxTokens = _Tokens, MaxCostUsd = _CostUsd, MaxRequests = _Requests, IncludeJudge = CountsJudge };
            }
        }

        /// <summary>
        /// Take away what others used.
        /// </summary>
        /// <param name="tokens">Input and output tokens. Minimum 0.</param>
        /// <param name="costUsd">Cost in US dollars, or null when it is not known. Minimum 0.</param>
        /// <param name="requests">Requests. Minimum 0.</param>
        /// <returns>This budget.</returns>
        internal StepBudget Without(long tokens, decimal? costUsd, long requests)
        {
            _Tokens -= Guard.Range(tokens, 0, Int64.MaxValue, nameof(tokens));
            _CostUsd -= Math.Max(costUsd ?? 0, 0);
            _Requests -= Guard.Range(requests, 0, Int64.MaxValue, nameof(requests));
            return this;
        }

        /// <summary>
        /// Keep the lower of two limits, for each kind.
        /// </summary>
        /// <param name="other">Other budget. Not null.</param>
        /// <returns>This budget.</returns>
        internal StepBudget AtMost(StepBudget other)
        {
            Guard.NotNull(other, nameof(other));
            // A comparison with null is false, so a missing limit gives way to the other one.
            if (_Tokens == null || other._Tokens < _Tokens) _Tokens = other._Tokens ?? _Tokens;
            if (_CostUsd == null || other._CostUsd < _CostUsd) _CostUsd = other._CostUsd ?? _CostUsd;
            if (_Requests == null || other._Requests < _Requests) _Requests = other._Requests ?? _Requests;
            return this;
        }
    }
}

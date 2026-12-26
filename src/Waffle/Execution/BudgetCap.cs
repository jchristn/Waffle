namespace Waffle.Execution
{
    using System;
    using Waffle.Configuration;

    /// <summary>
    /// The limits of one scope, checked against the usage of the whole run.
    /// </summary>
    internal sealed class BudgetCap
    {
        internal string Label { get; }

        // Code of the scope in the profile the limits are from, or null for limits of the request.
        internal string? Scope { get; }

        internal RunLimits Limits { get; }

        // Whether the usage that is compared with the limits includes the judge.
        internal bool CountsJudge
        {
            get { return Limits.CountsJudge; }
        }

        internal BudgetCap(string label, RunLimits limits, string? scope = null)
        {
            Scope = scope;
            Label = Guard.NotNull(label, nameof(label));
            Limits = Guard.NotNull(limits, nameof(limits));
        }

        internal bool Reached(long tokens, decimal? cost)
        {
            return (Limits.MaxTokens != null && tokens >= Limits.MaxTokens.Value) || (Limits.MaxCostUsd != null && cost != null && cost.Value >= Limits.MaxCostUsd.Value);
        }

        internal string ReachedLimit(long tokens)
        {
            return Limits.MaxTokens != null && tokens >= Limits.MaxTokens.Value ? "maxTokens" : "maxCostUsd";
        }

        // What would pass a limit if a request used all it may: a setting name, or null when there is room.
        internal string? Exceeded(decimal tokens, decimal? cost)
        {
            if (Limits.MaxTokens != null && tokens > Limits.MaxTokens.Value) return "maxTokens";
            return Limits.MaxCostUsd != null && cost != null && cost.Value > Limits.MaxCostUsd.Value ? "maxCostUsd" : null;
        }

        internal bool RequestsSpent(long requests)
        {
            return Limits.MaxRequests != null && requests >= Limits.MaxRequests.Value;
        }
    }
}

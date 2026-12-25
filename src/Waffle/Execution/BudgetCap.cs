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

        internal RunLimits Limits { get; }

        internal BudgetCap(string label, RunLimits limits)
        {
            Label = Guard.NotNull(label, nameof(label));
            Limits = Guard.NotNull(limits, nameof(limits));
        }

        internal bool Reached(long tokens, decimal? cost)
        {
            return (Limits.MaxTokens != null && tokens >= Limits.MaxTokens.Value) || (Limits.MaxCostUsd != null && cost != null && cost.Value >= Limits.MaxCostUsd.Value);
        }

        internal bool RequestsSpent(long requests)
        {
            return Limits.MaxRequests != null && requests >= Limits.MaxRequests.Value;
        }
    }
}

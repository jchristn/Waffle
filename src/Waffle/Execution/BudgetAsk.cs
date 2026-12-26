namespace Waffle.Execution
{
    using Waffle.Hosting;

    /// <summary>
    /// What a request of a run asks its budget for. How much that is can grow while it waits, because the budget learns from
    /// the requests that end.
    /// </summary>
    internal sealed class BudgetAsk
    {
        /// <summary>
        /// Estimated input tokens. Zero or more.
        /// </summary>
        internal long Input { get; }

        /// <summary>
        /// Most output tokens, or null when the request sets no maximum. Zero or more.
        /// </summary>
        internal long? MaxOutput { get; }

        /// <summary>
        /// Whether the request is an agent episode.
        /// </summary>
        internal bool Episode { get; }

        /// <summary>
        /// The reservation that the request is part of, or null.
        /// </summary>
        internal BudgetReservation? Outer { get; }

        /// <summary>
        /// What a shared budget is asked for, or null before the request got room in its run.
        /// </summary>
        internal TokenBudgetRequest? Shared { get; set; } = null;

        /// <summary>
        /// Whether the request goes to a judge.
        /// </summary>
        internal bool Judge { get; init; } = false;

        /// <summary>
        /// Prices of the judge, or null when they are not known. Not used for the tested model, whose prices the budget knows.
        /// </summary>
        internal PricingSettings? JudgePricing { get; init; } = null;

        internal BudgetAsk(long input, long? maxOutput, bool episode, BudgetReservation? outer)
        {
            Input = Guard.AtLeastZero(input);
            MaxOutput = Guard.AtLeastZero(maxOutput);
            Episode = episode;
            Outer = outer;
        }
    }
}

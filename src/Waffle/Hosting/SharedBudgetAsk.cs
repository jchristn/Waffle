namespace Waffle.Hosting
{
    using Waffle.Execution;

    /// <summary>
    /// What a shared budget is asked for, and for whom.
    /// </summary>
    internal sealed class SharedBudgetAsk
    {
        /// <summary>
        /// Tokens and cost.
        /// </summary>
        internal TokenBudgetRequest Request { get; }

        /// <summary>
        /// The reservation of the run that asks, or null when a host asked by itself.
        /// </summary>
        internal BudgetReservation? Owner { get; }

        internal SharedBudgetAsk(TokenBudgetRequest request, BudgetReservation? owner)
        {
            Request = Guard.NotNull(request, nameof(request));
            Owner = owner;
        }
    }
}

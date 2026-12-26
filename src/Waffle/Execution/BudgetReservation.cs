namespace Waffle.Execution
{
    using System;
    using System.Threading;
    using Waffle.Hosting;

    /// <summary>
    /// Room in a run's budget for one request in flight. Settle replaces it with the real use; Dispose without Settle
    /// gives it back. Only the first of them counts.
    /// </summary>
    public sealed class BudgetReservation : IDisposable, IBudgetRoom
    {
        private readonly RunBudget _Budget;
        private int _WaitingInside = 0;
        private int _Done = 0;

        /// <summary>
        /// Tokens set aside, input and output together.
        /// </summary>
        public long Tokens { get; }

        internal decimal Cost { get; }

        internal ITokenReservation? Shared { get; set; }

        // The reservation of the request that this one was made inside, or null.
        internal BudgetReservation? Outer { get; }

        // Whether the request goes to a judge, and the judge's prices if they are known.
        internal bool Judge { get; init; } = false;

        internal PricingSettings? JudgePricing { get; init; } = null;

        int IBudgetRoom.WaitingInside
        {
            get { return _WaitingInside; }
            set { _WaitingInside = Guard.AtLeastZero(value); }
        }

        internal BudgetReservation(RunBudget budget, long tokens, decimal cost, BudgetReservation? outer = null)
        {
            _Budget = Guard.NotNull(budget, nameof(budget));
            Tokens = Guard.AtLeastZero(tokens);
            Cost = Guard.AtLeastZero((decimal?)cost)!.Value;
            Outer = outer;
        }

        /// <summary>
        /// Count what the request really used.
        /// </summary>
        /// <param name="input">Input tokens. Clamped to 0 or more.</param>
        /// <param name="output">Output tokens. Clamped to 0 or more.</param>
        public void Settle(long input, long output)
        {
            if (Interlocked.Exchange(ref _Done, 1) != 0) return;
            _Budget.Settle(this, Guard.AtLeastZero(input), Guard.AtLeastZero(output));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _Done, 1) == 0) _Budget.Release(this);
            Shared?.Dispose();
        }
    }
}

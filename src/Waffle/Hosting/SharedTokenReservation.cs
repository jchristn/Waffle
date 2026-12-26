namespace Waffle.Hosting
{
    using System;
    using System.Threading;
    using Waffle.Execution;

    /// <summary>
    /// A reservation of SharedTokenBudget. Only its first Settle or Dispose counts.
    /// </summary>
    internal sealed class SharedTokenReservation : ITokenReservation, IBudgetRoom
    {
        private readonly SharedTokenBudget _Budget;
        private readonly TokenBudgetRequest _Request;
        private int _Done = 0;
        private int _WaitingInside = 0;

        /// <inheritdoc />
        public int WaitingInside
        {
            get { return _WaitingInside; }
            set { _WaitingInside = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// What was set aside.
        /// </summary>
        internal TokenBudgetRequest Request
        {
            get { return _Request; }
        }

        /// <summary>
        /// The reservation of the run that this one belongs to, or null when a host asked by itself.
        /// </summary>
        internal BudgetReservation? Owner { get; }

        internal SharedTokenReservation(SharedTokenBudget budget, TokenBudgetRequest request, BudgetReservation? owner)
        {
            _Budget = Guard.NotNull(budget, nameof(budget));
            _Request = Guard.NotNull(request, nameof(request));
            Owner = owner;
        }

        /// <inheritdoc />
        public void Settle(long inputTokens, long outputTokens, decimal? costUsd)
        {
            if (Interlocked.Exchange(ref _Done, 1) == 0) _Budget.Settle(this, Guard.AtLeastZero(inputTokens), Guard.AtLeastZero(outputTokens), Guard.AtLeastZero(costUsd));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Settle(0, 0, null);
        }
    }
}

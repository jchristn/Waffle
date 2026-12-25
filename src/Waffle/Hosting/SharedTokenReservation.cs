namespace Waffle.Hosting
{
    using System;
    using System.Threading;

    /// <summary>
    /// A reservation of SharedTokenBudget. Only its first Settle or Dispose counts.
    /// </summary>
    internal sealed class SharedTokenReservation : ITokenReservation
    {
        private readonly SharedTokenBudget _Budget;
        private readonly TokenBudgetRequest _Request;
        private int _Done = 0;

        internal SharedTokenReservation(SharedTokenBudget budget, TokenBudgetRequest request)
        {
            _Budget = Guard.NotNull(budget, nameof(budget));
            _Request = Guard.NotNull(request, nameof(request));
        }

        /// <inheritdoc />
        public void Settle(long inputTokens, long outputTokens, decimal? costUsd)
        {
            if (Interlocked.Exchange(ref _Done, 1) == 0) _Budget.Settle(_Request, Guard.AtLeastZero(inputTokens), Guard.AtLeastZero(outputTokens), Guard.AtLeastZero(costUsd));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Settle(0, 0, null);
        }
    }
}

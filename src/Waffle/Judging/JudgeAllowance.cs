namespace Waffle.Judging
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Hosting;

    /// <summary>
    /// Room in the limits of a run for the requests of one judge call. Thread safe.
    /// </summary>
    public sealed class JudgeAllowance
    {
        private readonly RunBudget _Budget;
        private readonly Action _Reached;
        private int _Asked = 0;
        private int _Counted = 0;

        internal JudgeAllowance(RunBudget budget, Action reached)
        {
            _Budget = Guard.NotNull(budget, nameof(budget));
            _Reached = Guard.NotNull(reached, nameof(reached));
        }

        // Why a request of this call was not sent, or null.
        internal JudgeLimitException? Refusal { get; private set; } = null;

        // The limit that keeps requests from being sent, as a code of RequestRefusals.
        internal string? RefusedBy
        {
            get { return _Budget.RefusedBy; }
        }

        /// <summary>
        /// Wait until one request may be sent. Take a place from JudgeRequest.Policy.Pacer or any other limiter first: requests of the
        /// tested model do it in that order too, and in another order they could wait for each other for ever.
        /// </summary>
        /// <param name="inputTokens">Estimated input tokens. Clamped to 0 or more.</param>
        /// <param name="maxOutputTokens">Most output tokens the request may use, or null for RunBudget.DefaultOutputTokens. Clamped to 0 or more.</param>
        /// <param name="pricing">Prices of the judge, or null when they are not known. The cost then does not count.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The room. Settle it with the real use, and dispose it when the request ended.</returns>
        /// <exception cref="JudgeLimitException">The request could pass a limit and must not be sent. Do not catch it: the trial then runs
        /// again when the run goes on, instead of counting as graded.</exception>
        /// <exception cref="OperationCanceledException">Canceled while waiting.</exception>
        public async Task<BudgetReservation> ReserveAsync(long inputTokens, long? maxOutputTokens, PricingSettings? pricing, CancellationToken token)
        {
            Interlocked.Increment(ref _Asked);
            BudgetReservation? room = await _Budget.ReserveJudgeAsync(Guard.AtLeastZero(inputTokens), Guard.AtLeastZero(maxOutputTokens), pricing, token).ConfigureAwait(false);
            return room ?? throw Refused();
        }

        /// <summary>
        /// Begin the call. Also keeps a judge that never asks for room from being called once nothing is left.
        /// </summary>
        /// <exception cref="JudgeLimitException">A limit was reached.</exception>
        internal void Open()
        {
            if (_Budget.JudgeClosed) throw Refused();
        }

        /// <summary>
        /// A request ended. Its use counts here when the judge did not ask for room.
        /// </summary>
        internal void Ended(AttemptMeasurement attempt, PricingSettings? pricing)
        {
            ArgumentNullException.ThrowIfNull(attempt);
            if (Volatile.Read(ref _Asked) < 1)
            {
                Interlocked.Increment(ref _Counted);
                decimal? cost = attempt.CostUsd ?? RunBudget.Cost(attempt.InputTokens, attempt.OutputTokens, pricing?.InputPerMillionTokens, pricing?.OutputPerMillionTokens);
                _Budget.AddJudge(1, attempt.InputTokens, attempt.OutputTokens, cost);
            }
            if (_Budget.Exceeded) _Reached();
        }

        /// <summary>
        /// End the call. A judge that neither asked nor reported anything counts as one request.
        /// </summary>
        internal void Close()
        {
            if (Volatile.Read(ref _Asked) < 1 && Volatile.Read(ref _Counted) < 1) _Budget.AddJudge(1, 0, 0, null);
            if (_Budget.Exceeded) _Reached();
        }

        private JudgeLimitException Refused()
        {
            _Reached();
            Refusal = new JudgeLimitException("The answer was not judged: " + _Budget.Reason() + ".");
            return Refusal;
        }
    }
}

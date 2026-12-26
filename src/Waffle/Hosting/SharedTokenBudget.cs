namespace Waffle.Hosting
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Execution;

    /// <summary>
    /// A budget in memory for several evaluators. A request has room when the tokens used, the tokens reserved by requests in
    /// flight and the most this request may use stay within the limit together. Without room it waits for requests in flight,
    /// in the order of asking, and is refused when nothing is in flight that could make room. Cost works the same way for evaluators that
    /// have prices; the use of the others counts as free. Both limits can change at any time. Thread safe.
    /// </summary>
    public sealed class SharedTokenBudget : ITokenBudget
    {
        private readonly object _Lock = new object();
        private long? _MaxTokens;
        private decimal? _MaxCostUsd;
        private long _Input = 0;
        private long _Output = 0;
        private decimal _Cost = 0;
        private decimal _ReservedTokens = 0;
        private decimal _ReservedCost = 0;
        private readonly BudgetQueue<SharedBudgetAsk, SharedTokenReservation> _Queue;

        /// <summary>
        /// Most tokens, input and output together, or null for no limit.
        /// Minimum 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Negative.</exception>
        public long? MaxTokens
        {
            get { lock (_Lock) return _MaxTokens; }
            set
            {
                Guard.Range(value, 0, Int64.MaxValue);
                lock (_Lock)
                {
                    _MaxTokens = value;
                    _Queue.Advance();
                }
            }
        }

        /// <summary>
        /// Highest cost, or null for no limit.
        /// Minimum 0.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Negative.</exception>
        public decimal? MaxCostUsd
        {
            get { lock (_Lock) return _MaxCostUsd; }
            set
            {
                if (value != null) ArgumentOutOfRangeException.ThrowIfNegative(value.Value, nameof(MaxCostUsd));
                lock (_Lock)
                {
                    _MaxCostUsd = value;
                    _Queue.Advance();
                }
            }
        }

        /// <summary>
        /// Input tokens used by finished requests.
        /// </summary>
        public long InputTokens
        {
            get { lock (_Lock) return _Input; }
        }

        /// <summary>
        /// Output tokens used by finished requests.
        /// </summary>
        public long OutputTokens
        {
            get { lock (_Lock) return _Output; }
        }

        /// <summary>
        /// Cost of finished requests, as far as the evaluators have prices.
        /// </summary>
        public decimal CostUsd
        {
            get { lock (_Lock) return _Cost; }
        }

        /// <summary>
        /// Tokens set aside for requests in flight.
        /// </summary>
        public long ReservedTokens
        {
            get { lock (_Lock) return (long)Math.Min(_ReservedTokens, Int64.MaxValue); }
        }

        /// <summary>
        /// Cost set aside for requests in flight.
        /// </summary>
        public decimal ReservedCostUsd
        {
            get { lock (_Lock) return _ReservedCost; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="maxTokens">Most tokens, 0 or more, or null for no limit.</param>
        /// <param name="maxCostUsd">Highest cost, 0 or more, or null for no limit.</param>
        /// <exception cref="ArgumentOutOfRangeException">A limit is negative.</exception>
        public SharedTokenBudget(long? maxTokens, decimal? maxCostUsd = null)
        {
            Guard.Range(maxTokens, 0L, Int64.MaxValue, nameof(maxTokens));
            if (maxCostUsd != null) ArgumentOutOfRangeException.ThrowIfNegative(maxCostUsd.Value, nameof(maxCostUsd));
            _Queue = new BudgetQueue<SharedBudgetAsk, SharedTokenReservation>(_Lock, Take, () => false, r => { });
            MaxTokens = maxTokens;
            MaxCostUsd = maxCostUsd;
        }

        /// <summary>
        /// Set tokens aside for a request that is about to be sent. Waits while there is no room and other reservations are
        /// open, so do not ask for a second one before the first is settled or disposed.
        /// </summary>
        /// <param name="request">What the request may use at most. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The reservation, or null when nothing in flight can make room.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="OperationCanceledException">Canceled before there was room.</exception>
        public Task<ITokenReservation?> ReserveAsync(TokenBudgetRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            // A copy, so that a caller that reuses its request cannot change what is given back.
            TokenBudgetRequest held = new TokenBudgetRequest { InputTokens = request.InputTokens, OutputTokens = request.OutputTokens, CostUsd = request.CostUsd };
            return WaitAsync(new SharedBudgetAsk(held, BudgetFlow.Current), BudgetFlow.Held(), token);
        }

        internal void Settle(SharedTokenReservation room, long input, long output, decimal? cost)
        {
            ArgumentNullException.ThrowIfNull(room);
            TokenBudgetRequest held = room.Request;
            lock (_Lock)
            {
                _ReservedTokens -= (decimal)held.InputTokens + held.OutputTokens;
                _ReservedCost = Math.Max(0, _ReservedCost - (held.CostUsd ?? 0));
                _Input = Guard.Add(_Input, input);
                _Output = Guard.Add(_Output, output);
                _Cost = Guard.Add(_Cost, cost ?? 0);
                _Queue.Leave(room);
            }
        }

        private async Task<ITokenReservation?> WaitAsync(SharedBudgetAsk ask, HashSet<BudgetReservation> held, CancellationToken token)
        {
            return await _Queue.EnterAsync(ask, r => r.Owner != null && held.Contains(r.Owner), token).ConfigureAwait(false);
        }

        // Called with the lock held.
        private SharedTokenReservation? Take(SharedBudgetAsk ask)
        {
            decimal tokens = (decimal)ask.Request.InputTokens + ask.Request.OutputTokens;
            decimal cost = ask.Request.CostUsd ?? 0;
            if (_MaxTokens != null && (decimal)_Input + _Output + _ReservedTokens + tokens > _MaxTokens.Value) return null;
            if (_MaxCostUsd != null && Guard.Add(Guard.Add(_Cost, _ReservedCost), cost) > _MaxCostUsd.Value) return null;
            _ReservedTokens += tokens;
            _ReservedCost = Guard.Add(_ReservedCost, cost);
            return new SharedTokenReservation(this, ask.Request, ask.Owner);
        }
    }
}

namespace Waffle.Hosting
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// A budget in memory for several evaluators. It refuses a request when the tokens used, the tokens reserved by requests
    /// in flight and the most this request may use exceed the limit together. Cost works the same way for evaluators that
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
                lock (_Lock) _MaxTokens = value;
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
                lock (_Lock) _MaxCostUsd = value;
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
            MaxTokens = maxTokens;
            MaxCostUsd = maxCostUsd;
        }

        /// <inheritdoc />
        public Task<ITokenReservation?> ReserveAsync(TokenBudgetRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            token.ThrowIfCancellationRequested();
            // A copy, so that a caller that reuses its request cannot change what is given back.
            TokenBudgetRequest held = new TokenBudgetRequest { InputTokens = request.InputTokens, OutputTokens = request.OutputTokens, CostUsd = request.CostUsd };
            decimal tokens = (decimal)held.InputTokens + held.OutputTokens;
            lock (_Lock)
            {
                if (_MaxTokens != null && (decimal)_Input + _Output + _ReservedTokens + tokens > _MaxTokens.Value) return Task.FromResult<ITokenReservation?>(null);
                if (_MaxCostUsd != null && Guard.Add(Guard.Add(_Cost, _ReservedCost), held.CostUsd ?? 0) > _MaxCostUsd.Value) return Task.FromResult<ITokenReservation?>(null);
                _ReservedTokens += tokens;
                _ReservedCost = Guard.Add(_ReservedCost, held.CostUsd ?? 0);
            }
            return Task.FromResult<ITokenReservation?>(new SharedTokenReservation(this, held));
        }

        internal void Settle(TokenBudgetRequest held, long input, long output, decimal? cost)
        {
            lock (_Lock)
            {
                _ReservedTokens -= (decimal)held.InputTokens + held.OutputTokens;
                _ReservedCost = Math.Max(0, _ReservedCost - (held.CostUsd ?? 0));
                _Input = Guard.Add(_Input, input);
                _Output = Guard.Add(_Output, output);
                _Cost = Guard.Add(_Cost, cost ?? 0);
            }
        }
    }
}

namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Configuration;
    using Waffle.Hosting;
    using Waffle.Telemetry;

    /// <summary>
    /// Tracks token use, requests and estimated cost across a run. A request reserves the most it may use before it is sent
    /// and settles with its real use, so a cap is passed only when a request uses more than was reserved for it. A request that
    /// finds no room waits for the requests in flight, which usually give a part of theirs back. The budget trips when a cap
    /// is reached, or when nothing is in flight and there is still no room; it then refuses every further request. Judge
    /// requests are not counted. Thread safe.
    /// </summary>
    public class RunBudget
    {
        /// <summary>
        /// Output tokens reserved for a request that sets no maximum, until a request of the run has used more: 1024.
        /// </summary>
        public const int DefaultOutputTokens = 1024;

        /// <summary>
        /// Name of the shared token budget among the limits that a run can reach.
        /// </summary>
        internal const string SharedLimit = "tokenBudget";

        private readonly List<BudgetCap> _Caps = new List<BudgetCap>();
        private readonly decimal? _PriceIn;
        private readonly decimal? _PriceOut;
        private readonly object _Lock = new object();
        private long _Input = 0;
        private long _Output = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private int _Exceeded = 0;
        private readonly ITokenBudget? _Shared;
        private readonly TokenBudgetRequest _Ask = new TokenBudgetRequest();
        private BudgetCap? _Tripped = null;
        private string? _TrippedLimit = null;
        private string? _Refusal = null;
        private KeyValuePair<string, string>? _Next = null;
        private int _InFlight = 0;
        private decimal _HeldTokens = 0;
        private decimal _HeldCost = 0;
        private long _LargestInput = 0;
        private long _LargestOutput = 0;
        private readonly BudgetQueue<BudgetAsk, BudgetReservation> _Queue;

        /// <summary>
        /// Input tokens so far.
        /// </summary>
        public long InputTokens
        {
            get { return Interlocked.Read(ref _Input); }
        }

        /// <summary>
        /// Output tokens so far.
        /// </summary>
        public long OutputTokens
        {
            get { return Interlocked.Read(ref _Output); }
        }

        /// <summary>
        /// Requests sent so far, retries included.
        /// </summary>
        public long Requests
        {
            get { return Interlocked.Read(ref _Requests); }
        }

        /// <summary>
        /// Requests that were sent again so far.
        /// </summary>
        public long Retries
        {
            get { return Interlocked.Read(ref _Retries); }
        }

        /// <summary>
        /// Estimated cost so far, or null when no prices were given.
        /// </summary>
        public decimal? CostUsd
        {
            get { return Cost(InputTokens, OutputTokens, _PriceIn, _PriceOut); }
        }

        /// <summary>
        /// True once a cap was reached or a request was refused.
        /// </summary>
        public bool Exceeded
        {
            get { return Volatile.Read(ref _Exceeded) == 1; }
        }

        /// <summary>
        /// Requests that hold a reservation.
        /// </summary>
        public int InFlight
        {
            get { lock (_Lock) return _InFlight; }
        }

        /// <summary>
        /// Setting that tripped the budget (maxRequests, maxTokens or maxCostUsd), "shared" for the shared budget, or null.
        /// </summary>
        internal string? TrippedLimit
        {
            get { lock (_Lock) return _TrippedLimit; }
        }

        // The limit that keeps requests from being sent, as a code of RequestRefusals.
        internal string? RefusedBy
        {
            get
            {
                string? limit = TrippedLimit;
                return limit == "shared" ? RequestRefusals.TokenBudget : limit;
            }
        }

        /// <summary>
        /// Why a request found no room, or null when none was refused for its size.
        /// </summary>
        internal string? Refusal
        {
            get { lock (_Lock) return _Refusal; }
        }

        /// <summary>
        /// Instantiate the budget.
        /// </summary>
        /// <param name="maxTokens">Token cap or null.</param>
        /// <param name="maxCost">Cost cap or null.</param>
        /// <param name="pricing">Prices.</param>
        public RunBudget(long? maxTokens, decimal? maxCost, PricingSettings? pricing)
            : this(new List<BudgetCap> { new BudgetCap("", new RunLimits { MaxTokens = maxTokens, MaxCostUsd = maxCost }) }, pricing, null, null)
        {
        }

        internal RunBudget(IEnumerable<BudgetCap> caps, PricingSettings? pricing, ITokenBudget? shared, TokenBudgetRequest? ask)
        {
            ArgumentNullException.ThrowIfNull(caps);
            _Queue = new BudgetQueue<BudgetAsk, BudgetReservation>(_Lock, Take, () => _Exceeded == 1, Refuse);
            _Shared = shared;
            if (ask != null) _Ask = ask;
            _Caps.AddRange(caps);
            _PriceIn = pricing?.InputPerMillionTokens;
            _PriceOut = pricing?.OutputPerMillionTokens;
        }

        /// <summary>
        /// Add usage and check the caps.
        /// </summary>
        /// <param name="input">Input tokens. Clamped to 0 or more.</param>
        /// <param name="output">Output tokens. Clamped to 0 or more.</param>
        /// <returns>True when a cap has been reached.</returns>
        public bool Add(long input, long output)
        {
            long i = AddTo(ref _Input, Guard.AtLeastZero(input));
            long o = AddTo(ref _Output, Guard.AtLeastZero(output));
            long tokens = Guard.Add(i, o);
            decimal? cost = Cost(i, o, _PriceIn, _PriceOut);
            BudgetCap? reached = _Caps.FirstOrDefault(c => c.Reached(tokens, cost));
            if (reached == null) return false;
            lock (_Lock)
            {
                Trip(reached, reached.ReachedLimit(tokens));
                _Queue.Advance();
            }
            return true;
        }

        /// <summary>
        /// Make room for a request that is about to be sent, and count it. Without a token or cost cap there is always room.
        /// Without room, this waits until requests in flight have given enough back. Requests get room in the order of asking.
        /// </summary>
        /// <param name="input">Estimated input tokens. Clamped to 0 or more.</param>
        /// <param name="maxOutput">Most output tokens the request may use, or null when it sets no maximum: then
        /// DefaultOutputTokens or the largest output of the run so far, whichever is more. Clamped to 0 or more.</param>
        /// <param name="episode">True for an agent episode, which sends many requests of its own. Neither its prompt nor a
        /// maximum for one response bounds it, so at least the largest use of an earlier request of the run is reserved.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The reservation, or null when nothing in flight can make room and the request must not be sent.</returns>
        /// <exception cref="OperationCanceledException">Canceled while waiting.</exception>
        public async Task<BudgetReservation?> ReserveAsync(long input, long? maxOutput, bool episode, CancellationToken token)
        {
            input = Guard.AtLeastZero(input);
            maxOutput = Guard.AtLeastZero(maxOutput);
            HashSet<BudgetReservation> held = BudgetFlow.Held();
            BudgetAsk ask = new BudgetAsk(input, maxOutput, episode, BudgetFlow.Current);
            BudgetReservation? ret = await _Queue.EnterAsync(ask, held.Contains, token).ConfigureAwait(false);
            if (ret == null || _Shared == null) return ret;
            bool granted = false;
            try
            {
                // The shared budget sees which requests this one is part of.
                using (new BudgetFlow(ret)) ret.Shared = await _Shared.ReserveAsync(ask.Shared!, token).ConfigureAwait(false);
                granted = ret.Shared != null;
                // Before the room goes back: nobody else may get it when everything stops.
                if (!granted) RefuseShared(ret);
            }
            finally
            {
                if (!granted)
                {
                    lock (_Lock) _Requests--;
                    ret.Dispose();
                }
            }
            return granted ? ret : null;
        }

        /// <summary>
        /// Count usage from before a run was interrupted.
        /// </summary>
        /// <param name="input">Input tokens. Clamped to 0 or more.</param>
        /// <param name="output">Output tokens. Clamped to 0 or more.</param>
        /// <param name="requests">Requests. Clamped to 0 or more.</param>
        /// <returns>True when a token or cost cap has already been reached.</returns>
        public bool Restore(long input, long output, long requests)
        {
            AddTo(ref _Requests, Guard.AtLeastZero(requests));
            return Add(Guard.AtLeastZero(input), Guard.AtLeastZero(output));
        }

        // Retries never count toward a cap on their own: the requests they send do.
        internal void AddRetries(long retries)
        {
            AddTo(ref _Retries, Guard.AtLeastZero(retries));
        }

        /// <summary>
        /// Usage against the cap that was reached.
        /// </summary>
        /// <returns>Text such as "1200 of 1000 tokens", with what the next request could have used when it found no room, or
        /// empty when no cap was reached.</returns>
        public string Describe()
        {
            BudgetCap? cap;
            lock (_Lock) cap = _Tripped;
            string? refusal;
            lock (_Lock) refusal = _Refusal;
            if (cap == null) return refusal ?? "";
            CultureInfo c = CultureInfo.InvariantCulture;
            List<string> parts = new List<string>();
            if (cap.Limits.MaxTokens != null) parts.Add(Guard.Add(InputTokens, OutputTokens).ToString(c) + " of " + cap.Limits.MaxTokens.Value.ToString(c) + " tokens");
            if (cap.Limits.MaxCostUsd != null && CostUsd != null) parts.Add(Reporting.UsdText.Short(Spent()) + " of " + Reporting.UsdText.Short(cap.Limits.MaxCostUsd.Value));
            if (cap.Limits.MaxRequests != null) parts.Add(Requests.ToString(c) + " of " + cap.Limits.MaxRequests.Value.ToString(c) + " requests");
            if (refusal != null) parts.Add(refusal);
            return String.Join(", ", parts) + (cap.Label.Length > 0 ? ", " + cap.Label : "");
        }

        // The numbers of Describe by name. Only limits that are set appear.
        internal Dictionary<string, string> DescribeValues()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            BudgetCap? cap;
            lock (_Lock)
            {
                cap = _Tripped;
                if (_Next != null) ret[_Next.Value.Key] = _Next.Value.Value;
            }
            if (cap == null) return ret;
            CultureInfo c = CultureInfo.InvariantCulture;
            if (cap.Limits.MaxTokens != null)
            {
                ret["tokens"] = Guard.Add(InputTokens, OutputTokens).ToString(c);
                ret["maxTokens"] = cap.Limits.MaxTokens.Value.ToString(c);
            }
            if (cap.Limits.MaxCostUsd != null && CostUsd != null)
            {
                ret["costUsd"] = Spent().ToString("0.############", c);
                ret["maxCostUsd"] = cap.Limits.MaxCostUsd.Value.ToString("0.######", c);
            }
            if (cap.Limits.MaxRequests != null)
            {
                ret["requests"] = Requests.ToString(c);
                ret["maxRequests"] = cap.Limits.MaxRequests.Value.ToString(c);
            }
            if (cap.Scope != null) ret["scope"] = cap.Scope;
            return ret;
        }

        /// <summary>
        /// Cost of a token count at the given prices, or null when no price is given.
        /// </summary>
        /// <param name="input">Input tokens. Below zero counts as zero.</param>
        /// <param name="output">Output tokens. Below zero counts as zero.</param>
        /// <param name="priceIn">USD per million input tokens. Below zero counts as zero.</param>
        /// <param name="priceOut">USD per million output tokens. Below zero counts as zero.</param>
        /// <returns>Cost or null.</returns>
        public static decimal? Cost(long input, long output, decimal? priceIn, decimal? priceOut)
        {
            input = Guard.AtLeastZero(input);
            output = Guard.AtLeastZero(output);
            if (priceIn == null && priceOut == null) return null;
            return Math.Round(Guard.Add(Part(input, priceIn), Part(output, priceOut)), 6);
        }

        // CostUsd before it is rounded to six digits, so that a tiny spend does not read as nothing.
        private decimal Spent()
        {
            return Guard.Add(Part(InputTokens, _PriceIn), Part(OutputTokens, _PriceOut));
        }

        /// <summary>
        /// The limits that stopped the run, each with what was used of it. A limit that a request would have passed is
        /// among them, although less than all of it was used. Empty while nothing was refused and no limit was reached.
        /// </summary>
        internal SortedDictionary<string, string> Reached()
        {
            SortedDictionary<string, string> ret = new SortedDictionary<string, string>(StringComparer.Ordinal);
            BudgetCap? cap;
            string? tripped;
            lock (_Lock)
            {
                cap = _Tripped;
                tripped = _TrippedLimit;
            }
            if (tripped == null) return ret;
            CultureInfo c = CultureInfo.InvariantCulture;
            long tokens = Guard.Add(InputTokens, OutputTokens);
            if (cap == null)
            {
                ret[SharedLimit] = tokens.ToString(c);
                return ret;
            }
            if (cap.Limits.MaxTokens != null && (tripped == "maxTokens" || tokens >= cap.Limits.MaxTokens.Value)) ret["limits.maxTokens"] = tokens.ToString(c) + " of " + cap.Limits.MaxTokens.Value.ToString(c);
            if (cap.Limits.MaxCostUsd != null && CostUsd != null && (tripped == "maxCostUsd" || CostUsd >= cap.Limits.MaxCostUsd.Value)) ret["limits.maxCostUsd"] = CostUsd.Value.ToString(c) + " of " + cap.Limits.MaxCostUsd.Value.ToString(c);
            if (cap.Limits.MaxRequests != null && (tripped == "maxRequests" || Requests >= cap.Limits.MaxRequests.Value)) ret["limits.maxRequests"] = Requests.ToString(c) + " of " + cap.Limits.MaxRequests.Value.ToString(c);
            return ret;
        }

        /// <summary>
        /// Further details of a reached limit for its record: what was used, and why a request was refused.
        /// </summary>
        internal Dictionary<string, string> Details(string used)
        {
            Guard.NotNull(used, nameof(used));
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal) { ["used"] = used };
            string? refusal = Refusal;
            if (refusal != null) ret["refused"] = refusal;
            return ret;
        }

        /// <summary>
        /// Why nothing more is sent. Never empty.
        /// </summary>
        internal string Reason()
        {
            string text = Describe();
            return text.Length > 0 ? text : "the budget is used up";
        }

        internal void Settle(BudgetReservation held, long input, long output)
        {
            ArgumentNullException.ThrowIfNull(held);
            lock (_Lock)
            {
                // In one step, so that no other request sees these tokens twice or not at all.
                GiveBack(held);
                Add(input, output);
                _LargestInput = Math.Max(_LargestInput, input);
                _LargestOutput = Math.Max(_LargestOutput, output);
                _Queue.Leave(held);
            }
            held.Shared?.Settle(input, output, Cost(input, output, _PriceIn, _PriceOut));
        }

        internal void Release(BudgetReservation held)
        {
            ArgumentNullException.ThrowIfNull(held);
            lock (_Lock)
            {
                GiveBack(held);
                _Queue.Leave(held);
            }
        }

        // Called with the lock held, as everything below that the queue calls.
        private void GiveBack(BudgetReservation held)
        {
            _InFlight--;
            _HeldTokens -= held.Tokens;
            _HeldCost = Math.Max(0, _HeldCost - held.Cost);
        }

        private BudgetReservation? Take(BudgetAsk ask)
        {
            TokenBudgetRequest most = Most(ask);
            decimal tokens = (decimal)most.InputTokens + most.OutputTokens;
            if (SpentCap() || LimitWithout(tokens, most.CostUsd, out _) != null) return null;
            BudgetReservation ret = new BudgetReservation(this, (long)Math.Min(tokens, Int64.MaxValue), most.CostUsd ?? 0, ask.Outer);
            _Requests++;
            _InFlight++;
            _HeldTokens += ret.Tokens;
            _HeldCost = Guard.Add(_HeldCost, ret.Cost);
            ask.Shared = most;
            return ret;
        }

        private TokenBudgetRequest Most(BudgetAsk ask)
        {
            long input = ask.Input;
            long most = ask.MaxOutput ?? Math.Max(DefaultOutputTokens, _LargestOutput);
            if (ask.Episode)
            {
                input = Math.Max(input, _LargestInput);
                most = Math.Max(most, _LargestOutput);
            }
            return new TokenBudgetRequest { InputTokens = input, OutputTokens = most, CostUsd = Cost(input, most, _PriceIn, _PriceOut), Purpose = _Ask.Purpose, RunId = _Ask.RunId, Labels = _Ask.Labels };
        }

        // What no request in flight can give back: the requests themselves, and tokens and money that are spent.
        private bool SpentCap()
        {
            long used = Guard.Add(_Input, _Output);
            decimal? cost = CostUsd;
            foreach (BudgetCap cap in _Caps)
            {
                if (cap.RequestsSpent(_Requests)) return Trip(cap, "maxRequests");
                if (cap.Reached(used, cost)) return Trip(cap, cap.ReachedLimit(used));
            }
            return false;
        }

        private BudgetCap? LimitWithout(decimal tokens, decimal? price, out string? limit)
        {
            long used = Guard.Add(_Input, _Output);
            decimal? cost = CostUsd;
            limit = null;
            foreach (BudgetCap cap in _Caps)
            {
                limit = cap.Exceeded(used + _HeldTokens + tokens, cost == null || price == null ? null : Guard.Add(Guard.Add(cost.Value, _HeldCost), price.Value));
                if (limit != null) return cap;
            }
            return null;
        }

        private void Refuse(BudgetAsk ask)
        {
            TokenBudgetRequest most = Most(ask);
            decimal tokens = (decimal)most.InputTokens + most.OutputTokens;
            string? limit;
            BudgetCap? cap = LimitWithout(tokens, most.CostUsd, out limit);
            if (cap == null || limit == null) return;
            CultureInfo c = CultureInfo.InvariantCulture;
            _Next = limit == "maxTokens"
                ? new KeyValuePair<string, string>("nextTokens", tokens.ToString("0", c))
                : new KeyValuePair<string, string>("nextCostUsd", most.CostUsd!.Value.ToString("0.######", c));
            _Refusal = limit == "maxTokens"
                ? "the next request could use " + tokens.ToString(c) + (_HeldTokens > 0 ? " besides " + _HeldTokens.ToString(c) + " in flight" : "")
                : "the next request could cost " + Reporting.UsdText.Short(most.CostUsd!.Value) + (_HeldCost > 0 ? " besides " + Reporting.UsdText.Short(_HeldCost) + " in flight" : "");
            Trip(cap, limit);
        }

        private void RefuseShared(BudgetReservation held)
        {
            lock (_Lock)
            {
                string tokens = held.Tokens.ToString(CultureInfo.InvariantCulture);
                _Refusal ??= "the shared token budget has no room for " + tokens + " more tokens";
                _Next ??= new KeyValuePair<string, string>("nextTokens", tokens);
                Trip(null, "shared");
            }
        }

        // Counts and prices below zero count as zero, and a cost stops at the largest amount.
        private static decimal Part(long tokens, decimal? price)
        {
            decimal each = Guard.AtLeastZero(price) ?? 0;
            decimal count = tokens;
            return each > 0 && count > Decimal.MaxValue / Math.Max(each, 1) ? Decimal.MaxValue : count * each / 1000000m;
        }

        private static long AddTo(ref long total, long more)
        {
            while (true)
            {
                long before = Interlocked.Read(ref total);
                long after = Guard.Add(before, more);
                if (Interlocked.CompareExchange(ref total, after, before) == before) return after;
            }
        }

        private bool Trip(BudgetCap? cap, string limit)
        {
            lock (_Lock)
            {
                if (_TrippedLimit == null)
                {
                    _Tripped = cap;
                    _TrippedLimit = limit;
                }
            }
            Interlocked.Exchange(ref _Exceeded, 1);
            return true;
        }
    }
}

namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using Waffle.Configuration;

    /// <summary>
    /// Tracks token use, requests and estimated cost across a run and trips when a cap is reached. Judge requests are not
    /// counted. Thread safe.
    /// </summary>
    public class RunBudget
    {
        private readonly List<BudgetCap> _Caps = new List<BudgetCap>();
        private readonly decimal? _PriceIn;
        private readonly decimal? _PriceOut;
        private readonly object _Lock = new object();
        private long _Input = 0;
        private long _Output = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private int _Exceeded = 0;
        private BudgetCap? _Tripped = null;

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
        /// True once a cap was reached.
        /// </summary>
        public bool Exceeded
        {
            get { return Volatile.Read(ref _Exceeded) == 1; }
        }

        /// <summary>
        /// Instantiate the budget.
        /// </summary>
        /// <param name="maxTokens">Token cap or null.</param>
        /// <param name="maxCost">Cost cap or null.</param>
        /// <param name="pricing">Prices.</param>
        public RunBudget(long? maxTokens, decimal? maxCost, PricingSettings? pricing)
            : this(new List<BudgetCap> { new BudgetCap("", new RunLimits { MaxTokens = maxTokens, MaxCostUsd = maxCost }) }, pricing)
        {
        }

        internal RunBudget(IEnumerable<BudgetCap> caps, PricingSettings? pricing)
        {
            ArgumentNullException.ThrowIfNull(caps);
            _Caps.AddRange(caps);
            _PriceIn = pricing?.InputPerMillionTokens;
            _PriceOut = pricing?.OutputPerMillionTokens;
        }

        /// <summary>
        /// Add usage and check the caps.
        /// </summary>
        /// <param name="input">Input tokens.</param>
        /// <param name="output">Output tokens.</param>
        /// <returns>True when a cap has been reached.</returns>
        public bool Add(long input, long output)
        {
            long i = Interlocked.Add(ref _Input, input);
            long o = Interlocked.Add(ref _Output, output);
            decimal? cost = Cost(i, o, _PriceIn, _PriceOut);
            return Trip(_Caps.FirstOrDefault(c => c.Reached(i + o, cost)));
        }

        /// <summary>
        /// Count a request that is about to be sent.
        /// </summary>
        /// <returns>False when a request cap is used up and the request must not be sent.</returns>
        public bool TryRequest()
        {
            lock (_Lock)
            {
                BudgetCap? spent = _Caps.FirstOrDefault(c => c.RequestsSpent(_Requests));
                if (spent == null)
                {
                    Interlocked.Increment(ref _Requests);
                    return true;
                }
                Trip(spent);
                return false;
            }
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
            Interlocked.Add(ref _Requests, Guard.AtLeastZero(requests));
            return Add(Guard.AtLeastZero(input), Guard.AtLeastZero(output));
        }

        // Retries never count toward a cap on their own: the requests they send do.
        internal void AddRetries(long retries)
        {
            Interlocked.Add(ref _Retries, Guard.AtLeastZero(retries));
        }

        /// <summary>
        /// Usage against the cap that was reached.
        /// </summary>
        /// <returns>Text such as "1200 of 1000 tokens", or empty when no cap was reached.</returns>
        public string Describe()
        {
            BudgetCap? cap;
            lock (_Lock) cap = _Tripped;
            if (cap == null) return "";
            CultureInfo c = CultureInfo.InvariantCulture;
            List<string> parts = new List<string>();
            if (cap.Limits.MaxTokens != null) parts.Add((InputTokens + OutputTokens).ToString(c) + " of " + cap.Limits.MaxTokens.Value.ToString(c) + " tokens");
            if (cap.Limits.MaxCostUsd != null && CostUsd != null) parts.Add("$" + CostUsd.Value.ToString("0.####", c) + " of $" + cap.Limits.MaxCostUsd.Value.ToString("0.####", c));
            if (cap.Limits.MaxRequests != null) parts.Add(Requests.ToString(c) + " of " + cap.Limits.MaxRequests.Value.ToString(c) + " requests");
            return String.Join(", ", parts) + (cap.Label.Length > 0 ? ", " + cap.Label : "");
        }

        // The numbers of Describe by name. Only limits that are set appear.
        internal Dictionary<string, string> DescribeValues()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            BudgetCap? cap;
            lock (_Lock) cap = _Tripped;
            if (cap == null) return ret;
            CultureInfo c = CultureInfo.InvariantCulture;
            if (cap.Limits.MaxTokens != null)
            {
                ret["tokens"] = (InputTokens + OutputTokens).ToString(c);
                ret["maxTokens"] = cap.Limits.MaxTokens.Value.ToString(c);
            }
            if (cap.Limits.MaxCostUsd != null && CostUsd != null)
            {
                ret["costUsd"] = CostUsd.Value.ToString("0.######", c);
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
        /// <param name="input">Input tokens.</param>
        /// <param name="output">Output tokens.</param>
        /// <param name="priceIn">USD per million input tokens.</param>
        /// <param name="priceOut">USD per million output tokens.</param>
        /// <returns>Cost or null.</returns>
        public static decimal? Cost(long input, long output, decimal? priceIn, decimal? priceOut)
        {
            if (priceIn == null && priceOut == null) return null;
            decimal c = 0m;
            if (priceIn != null) c += input * priceIn.Value / 1000000m;
            if (priceOut != null) c += output * priceOut.Value / 1000000m;
            return Math.Round(c, 6);
        }

        /// <summary>
        /// The settings whose value stopped the run, each with what was used of it. Empty while no limit was reached.
        /// </summary>
        internal SortedDictionary<string, string> Reached()
        {
            SortedDictionary<string, string> ret = new SortedDictionary<string, string>(StringComparer.Ordinal);
            BudgetCap? cap;
            lock (_Lock) cap = _Tripped;
            if (cap == null) return ret;
            CultureInfo c = CultureInfo.InvariantCulture;
            long tokens = InputTokens + OutputTokens;
            if (cap.Limits.MaxTokens != null && tokens >= cap.Limits.MaxTokens.Value) ret["limits.maxTokens"] = tokens.ToString(c) + " of " + cap.Limits.MaxTokens.Value.ToString(c);
            if (cap.Limits.MaxCostUsd != null && CostUsd >= cap.Limits.MaxCostUsd.Value) ret["limits.maxCostUsd"] = CostUsd!.Value.ToString(c) + " of " + cap.Limits.MaxCostUsd.Value.ToString(c);
            if (cap.Limits.MaxRequests != null && Requests >= cap.Limits.MaxRequests.Value) ret["limits.maxRequests"] = Requests.ToString(c) + " of " + cap.Limits.MaxRequests.Value.ToString(c);
            return ret;
        }

        private bool Trip(BudgetCap? cap)
        {
            if (cap == null) return false;
            lock (_Lock) _Tripped ??= cap;
            Interlocked.Exchange(ref _Exceeded, 1);
            return true;
        }
    }
}

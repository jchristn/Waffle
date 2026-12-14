namespace Waffle.Execution
{
    using System;
    using System.Threading;

    /// <summary>
    /// Tracks token use and estimated cost across a run and trips when a cap is reached. Thread safe.
    /// </summary>
    public class RunBudget
    {
        private readonly long? _MaxTokens;
        private readonly decimal? _MaxCost;
        private readonly decimal? _PriceIn;
        private readonly decimal? _PriceOut;
        private long _Input = 0;
        private long _Output = 0;
        private int _Exceeded = 0;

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
        {
            _MaxTokens = maxTokens;
            _MaxCost = maxCost;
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
            bool over = false;
            if (_MaxTokens != null && i + o >= _MaxTokens.Value) over = true;
            decimal? cost = Cost(i, o, _PriceIn, _PriceOut);
            if (_MaxCost != null && cost != null && cost.Value >= _MaxCost.Value) over = true;
            if (over) Interlocked.Exchange(ref _Exceeded, 1);
            return over;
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
    }
}

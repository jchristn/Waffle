namespace Waffle.Performance
{
    /// <summary>
    /// What the measurement used, warm-up and retries included. Failed requests report no tokens.
    /// </summary>
    public class PerformanceUsage
    {
        private long _Requests = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _CostUsd = null;

        /// <summary>
        /// Requests sent. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether any count was estimated.
        /// </summary>
        public bool Estimated { get; set; } = false;

        /// <summary>
        /// Estimated cost in US dollars, or null without prices. Minimum 0; a lower number becomes 0.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Guard.AtLeastZero(value); }
        }
    }
}

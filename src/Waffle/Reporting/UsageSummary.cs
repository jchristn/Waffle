namespace Waffle.Reporting
{
    /// <summary>
    /// Usage across a run.
    /// </summary>
    public class UsageSummary
    {
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _JudgeRequests = 0;
        private decimal? _EstimatedCostUsd = null;

        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests sent to the judge.
        /// </summary>
        public long JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost when prices were given, otherwise null.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when some token counts were estimated because the subject does not report usage.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;
    }
}

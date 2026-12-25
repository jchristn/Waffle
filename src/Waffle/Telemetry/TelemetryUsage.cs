namespace Waffle.Telemetry
{
    /// <summary>
    /// Token counts and cost, shared by the records that have them.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public abstract class TelemetryUsage : TelemetryRecord
    {
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private long? _CachedInputTokens = null;
        private long? _CacheWriteTokens = null;
        private long? _ReasoningTokens = null;
        private long? _TotalTokens = null;
        private decimal? _InputPricePerMillion = null;
        private decimal? _OutputPricePerMillion = null;
        private decimal? _CostUsd = null;

        /// <summary>
        /// Input tokens.
        /// Minimum 0.
        /// </summary>
        public long? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// Minimum 0.
        /// </summary>
        public long? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens read from a prompt cache.
        /// Minimum 0.
        /// </summary>
        public long? CachedInputTokens
        {
            get { return _CachedInputTokens; }
            set { _CachedInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens written to a prompt cache.
        /// Minimum 0.
        /// </summary>
        public long? CacheWriteTokens
        {
            get { return _CacheWriteTokens; }
            set { _CacheWriteTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tokens spent on reasoning.
        /// Minimum 0.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input and output tokens together.
        /// Minimum 0.
        /// </summary>
        public long? TotalTokens
        {
            get { return _TotalTokens; }
            set { _TotalTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Price used for a million input tokens.
        /// Minimum 0.
        /// </summary>
        public decimal? InputPricePerMillion
        {
            get { return _InputPricePerMillion; }
            set { _InputPricePerMillion = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Price used for a million output tokens.
        /// Minimum 0.
        /// </summary>
        public decimal? OutputPricePerMillion
        {
            get { return _OutputPricePerMillion; }
            set { _OutputPricePerMillion = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost at the prices used.
        /// Minimum 0.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Guard.AtLeastZero(value); }
        }
    }
}

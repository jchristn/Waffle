namespace Waffle.Subjects
{
    /// <summary>
    /// Token counts for one request or a whole run.
    /// </summary>
    public class TokenUsage
    {
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long? _CachedInputTokens = null;
        private long? _CacheWriteTokens = null;
        private long? _ReasoningTokens = null;

        /// <summary>
        /// Input tokens. SubjectCapabilities.InputIncludesCached says whether cached ones are among them.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens. SubjectCapabilities.OutputIncludesReasoning says whether reasoning is among them.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens read from a prompt cache, or null when not reported.
        /// </summary>
        public long? CachedInputTokens
        {
            get { return _CachedInputTokens; }
            set { _CachedInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens written to a prompt cache, or null when not reported.
        /// </summary>
        public long? CacheWriteTokens
        {
            get { return _CacheWriteTokens; }
            set { _CacheWriteTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tokens spent on reasoning, or null when not reported.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = Guard.AtLeastZero(value); }
        }
    }
}

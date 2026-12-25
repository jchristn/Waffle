namespace Waffle.Subjects
{
    /// <summary>
    /// The result of one agent episode.
    /// </summary>
    public class EpisodeResult
    {
        private string _FinalMessage = "";
        private long? _Turns = null;
        private long? _ToolCalls = null;
        private decimal? _CostUsd = null;
        private string _StandardError = "";

        /// <summary>
        /// The agent's final message. Never null.
        /// </summary>
        public string FinalMessage
        {
            get { return _FinalMessage; }
            set { _FinalMessage = value ?? ""; }
        }

        /// <summary>
        /// Token usage when the harness reports it, otherwise null.
        /// </summary>
        public TokenUsage? Usage { get; set; }

        /// <summary>
        /// Process exit code.
        /// Any value is valid.
        /// </summary>
        public int ExitCode { get; set; } = 0;

        /// <summary>
        /// Model reported by the harness, when known.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Captured stderr, truncated.
        /// </summary>
        public string StandardError
        {
            get { return _StandardError; }
            set { _StandardError = value ?? ""; }
        }

        /// <summary>
        /// The harness's id for its session, or null. Any value is valid.
        /// </summary>
        public string? SessionId { get; set; }

        /// <summary>
        /// Turns the harness reported, or null. Minimum 0. Lower values are raised.
        /// </summary>
        public long? Turns
        {
            get { return _Turns; }
            set { _Turns = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls the harness reported, or null. Minimum 0. Lower values are raised.
        /// </summary>
        public long? ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost in US dollars the harness reported, or null. Minimum 0. Lower values are raised.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Guard.AtLeastZero(value); }
        }
    }
}

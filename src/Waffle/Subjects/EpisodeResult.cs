namespace Waffle.Subjects
{
    /// <summary>
    /// The result of one agent episode.
    /// </summary>
    public class EpisodeResult
    {
        private string _FinalMessage = "";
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
    }
}

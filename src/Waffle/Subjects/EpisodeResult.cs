namespace Waffle.Subjects
{
    /// <summary>
    /// The result of one agent episode.
    /// </summary>
    public class EpisodeResult
    {
        /// <summary>
        /// The agent's final message. Never null.
        /// </summary>
        public string FinalMessage { get; set; } = "";

        /// <summary>
        /// Token usage when the harness reports it, otherwise null.
        /// </summary>
        public TokenUsage? Usage { get; set; }

        /// <summary>
        /// Process exit code.
        /// </summary>
        public int ExitCode { get; set; } = 0;

        /// <summary>
        /// Model reported by the harness, when known.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Captured stderr, truncated.
        /// </summary>
        public string StandardError { get; set; } = "";
    }
}

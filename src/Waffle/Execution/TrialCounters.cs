namespace Waffle.Execution
{
    /// <summary>
    /// Request, retry and token counts for one trial. Not thread safe; one per trial.
    /// </summary>
    public class TrialCounters
    {
        /// <summary>
        /// Requests sent.
        /// </summary>
        public int Requests { get; set; } = 0;

        /// <summary>
        /// Retries after transient errors.
        /// </summary>
        public int Retries { get; set; } = 0;

        /// <summary>
        /// Input tokens (reported or estimated).
        /// </summary>
        public long InputTokens { get; set; } = 0;

        /// <summary>
        /// Output tokens (reported or estimated).
        /// </summary>
        public long OutputTokens { get; set; } = 0;

        /// <summary>
        /// True when some counts were estimated at four characters per token.
        /// </summary>
        public bool Estimated { get; set; } = false;
    }
}

namespace Waffle.Reporting
{
    /// <summary>
    /// Usage across a run.
    /// </summary>
    public class UsageSummary
    {
        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens { get; set; } = 0;

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens { get; set; } = 0;

        /// <summary>
        /// Requests.
        /// </summary>
        public long Requests { get; set; } = 0;

        /// <summary>
        /// Retries.
        /// </summary>
        public long Retries { get; set; } = 0;

        /// <summary>
        /// Requests sent to the judge.
        /// </summary>
        public long JudgeRequests { get; set; } = 0;

        /// <summary>
        /// Estimated cost when prices were given, otherwise null.
        /// </summary>
        public decimal? EstimatedCostUsd { get; set; }

        /// <summary>
        /// True when some token counts were estimated because the subject does not report usage.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;
    }
}

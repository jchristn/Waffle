namespace Waffle.Reporting
{
    using System.Collections.Generic;
    using Waffle.Graders;
    using Waffle.Subjects;

    /// <summary>
    /// One trial of one case.
    /// </summary>
    public class TrialResult
    {
        /// <summary>
        /// One-based trial number.
        /// </summary>
        public int Trial { get; set; } = 1;

        /// <summary>
        /// Status.
        /// </summary>
        public TrialStatusEnum Status { get; set; } = TrialStatusEnum.Graded;

        /// <summary>
        /// Fraction of required graded checks that passed; 0 for an error.
        /// </summary>
        public double Score { get; set; } = 0;

        /// <summary>
        /// Duration in milliseconds.
        /// </summary>
        public long DurationMs { get; set; } = 0;

        /// <summary>
        /// Token usage.
        /// </summary>
        public TokenUsage? Usage { get; set; }

        /// <summary>
        /// Requests sent.
        /// </summary>
        public int Requests { get; set; } = 0;

        /// <summary>
        /// Retries.
        /// </summary>
        public int Retries { get; set; } = 0;

        /// <summary>
        /// Error message for an errored trial (no secrets).
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Check results.
        /// </summary>
        public List<CheckResult> Checks { get; set; } = new List<CheckResult>();

        /// <summary>
        /// Key into the report transcripts, when retained.
        /// </summary>
        public string? TranscriptRef { get; set; }
    }
}

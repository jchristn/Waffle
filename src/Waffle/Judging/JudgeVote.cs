namespace Waffle.Judging
{
    /// <summary>
    /// One of several independent verdicts on the same check.
    /// </summary>
    public class JudgeVote
    {
        /// <summary>
        /// The verdict, or null when the judge gave none.
        /// </summary>
        public bool? Passed { get; set; }

        /// <summary>
        /// Evidence the judge quoted, or null.
        /// </summary>
        public string? Evidence { get; set; }

        /// <summary>
        /// Why the judge gave no verdict, or null.
        /// </summary>
        public string? Error { get; set; }
    }
}

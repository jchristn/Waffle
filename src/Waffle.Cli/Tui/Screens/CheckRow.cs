namespace Waffle.Cli.Tui.Screens
{
    /// <summary>
    /// One check of one trial, as listed on the Case detail screen.
    /// </summary>
    public class CheckRow
    {
        /// <summary>
        /// One-based trial number.
        /// </summary>
        public int Trial { get; set; } = 1;

        /// <summary>
        /// Check id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// passed, FAILED, not graded, or info for informational checks.
        /// </summary>
        public string Status { get; set; } = "";

        /// <summary>
        /// Grader type, with "(judge)" when a judge produced the result.
        /// </summary>
        public string GradedBy { get; set; } = "";

        /// <summary>
        /// Evidence.
        /// </summary>
        public string Evidence { get; set; } = "";
    }
}

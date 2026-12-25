namespace Waffle.Cli.Tui.Screens
{
    /// <summary>
    /// One check of one trial, as listed on the Case detail screen.
    /// </summary>
    public class CheckRow
    {
        private int _Trial = 1;
        private string _Id = "";
        private string _Status = "";
        private string _GradedBy = "";
        private string _Evidence = "";

        /// <summary>
        /// One-based trial number.
        /// Values below 1 count as 1.
        /// </summary>
        public int Trial
        {
            get { return _Trial; }
            set { _Trial = CliGuard.AtLeast(value, 1); }
        }

        /// <summary>
        /// Check id.
        /// Not null.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// passed, FAILED, not graded, or info for informational checks.
        /// Not null.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Grader type, with "(judge)" when a judge produced the result.
        /// Not null.
        /// </summary>
        public string GradedBy
        {
            get { return _GradedBy; }
            set { _GradedBy = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Evidence.
        /// Not null.
        /// </summary>
        public string Evidence
        {
            get { return _Evidence; }
            set { _Evidence = CliGuard.NotNull(value); }
        }
    }
}

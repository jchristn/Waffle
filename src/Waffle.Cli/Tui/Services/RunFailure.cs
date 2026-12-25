namespace Waffle.Cli.Tui.Services
{
    /// <summary>
    /// A failed check or an errored trial seen during a run.
    /// </summary>
    public class RunFailure
    {
        private string _Text = "";
        private string _Detail = "";

        /// <summary>
        /// Case, trial and check, for example "output.json.basic/v0 trial 1: parses".
        /// Not null.
        /// </summary>
        public string Text
        {
            get { return _Text; }
            set { _Text = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Evidence or error message.
        /// Not null.
        /// </summary>
        public string Detail
        {
            get { return _Detail; }
            set { _Detail = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True for an errored trial, false for a failed check.
        /// </summary>
        public bool IsError { get; set; } = false;
    }
}

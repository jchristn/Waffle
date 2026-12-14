namespace Waffle.Cli.Tui.Services
{
    /// <summary>
    /// A failed check or an errored trial seen during a run.
    /// </summary>
    public class RunFailure
    {
        /// <summary>
        /// Case, trial and check, for example "output.json.basic/v0 trial 1: parses".
        /// </summary>
        public string Text { get; set; } = "";

        /// <summary>
        /// Evidence or error message.
        /// </summary>
        public string Detail { get; set; } = "";

        /// <summary>
        /// True for an errored trial, false for a failed check.
        /// </summary>
        public bool IsError { get; set; } = false;
    }
}

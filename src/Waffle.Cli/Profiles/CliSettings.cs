namespace Waffle.Cli.Profiles
{
    using System.Collections.Generic;

    /// <summary>
    /// CLI and TUI settings, stored in settings.json in the config folder. Never holds secrets.
    /// </summary>
    public class CliSettings
    {
        /// <summary>
        /// Results folder used by the TUI and by run when --results-dir is not given from the TUI. Default results.
        /// </summary>
        public string ResultsDirectory { get; set; } = "results";

        /// <summary>
        /// Default depth: quick, standard or thorough. Default standard.
        /// </summary>
        public string DefaultDepth { get; set; } = "standard";

        /// <summary>
        /// TUI theme name. Default "default".
        /// </summary>
        public string Theme { get; set; } = "default";

        /// <summary>
        /// Runs the TUI executes at once, 1 to 8. Other runs wait in the queue.
        /// </summary>
        public int RunConcurrency { get; set; } = 1;

        /// <summary>
        /// Profile preselected in the TUI, or null.
        /// </summary>
        public string? DefaultProfile { get; set; } = null;

        /// <summary>
        /// Suite folders the TUI loads next to the built-in suites, as full paths. The template editor saves new
        /// templates into the first one, and evaluations started from the TUI include them.
        /// </summary>
        public List<string> SuiteDirectories { get; set; } = new List<string>();
    }
}

namespace Waffle.Cli.Profiles
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// CLI and TUI settings, stored in settings.json in the config folder. Never holds secrets.
    /// </summary>
    public class CliSettings
    {
        private string _ResultsDirectory = "results";
        private string _DefaultDepth = "standard";
        private string _Theme = "default";
        private int _RunConcurrency = 1;
        private List<string> _SuiteDirectories = new List<string>();

        /// <summary>
        /// Results folder used by the TUI and by run when --results-dir is not given from the TUI. Default results.
        /// Not null.
        /// </summary>
        public string ResultsDirectory
        {
            get { return _ResultsDirectory; }
            set { _ResultsDirectory = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Default depth: quick, standard or thorough. Default standard.
        /// Not null.
        /// </summary>
        public string DefaultDepth
        {
            get { return _DefaultDepth; }
            set { _DefaultDepth = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// TUI theme name. Default "default".
        /// Not null.
        /// </summary>
        public string Theme
        {
            get { return _Theme; }
            set { _Theme = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Runs the TUI executes at once, 1 to 8. Other runs wait in the queue.
        /// Clamped to 1 to 8. Default 1.
        /// </summary>
        public int RunConcurrency
        {
            get { return _RunConcurrency; }
            set { _RunConcurrency = Math.Clamp(value, 1, 8); }
        }

        /// <summary>
        /// Profile preselected in the TUI, or null.
        /// </summary>
        public string? DefaultProfile { get; set; } = null;

        /// <summary>
        /// Suite folders the TUI loads next to the built-in suites, as full paths. The template editor saves new
        /// templates into the first one, and evaluations started from the TUI include them.
        /// Not null, and without null items.
        /// </summary>
        public List<string> SuiteDirectories
        {
            get { return _SuiteDirectories; }
            set { _SuiteDirectories = CliGuard.NoNulls(value); }
        }
    }
}

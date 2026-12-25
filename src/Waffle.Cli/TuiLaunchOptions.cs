namespace Waffle.Cli
{
    using Waffle.Cli.Profiles;

    /// <summary>
    /// What the TUI opens with.
    /// </summary>
    public class TuiLaunchOptions
    {
        private string _ResultsDirectory = "results";
        private CliEnvironment _Env = new CliEnvironment();
        private CliSettings _Settings = new CliSettings();
        private string _ConfigDirectory = "";

        /// <summary>
        /// Results folder listed on the home screen.
        /// Not null.
        /// </summary>
        public string ResultsDirectory
        {
            get { return _ResultsDirectory; }
            set { _ResultsDirectory = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Report to open directly (waffle view), or null for the home screen.
        /// </summary>
        public string? ReportPath { get; set; } = null;

        /// <summary>
        /// The CLI environment (streams and hooks).
        /// Not null.
        /// </summary>
        public CliEnvironment Env
        {
            get { return _Env; }
            set { _Env = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// CLI settings in effect.
        /// Not null.
        /// </summary>
        public CliSettings Settings
        {
            get { return _Settings; }
            set { _Settings = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Folder holding profiles.json and settings.json.
        /// Not null.
        /// </summary>
        public string ConfigDirectory
        {
            get { return _ConfigDirectory; }
            set { _ConfigDirectory = CliGuard.NotNull(value); }
        }
    }
}

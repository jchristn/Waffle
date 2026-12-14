namespace Waffle.Cli
{
    using Waffle.Cli.Profiles;

    /// <summary>
    /// What the TUI opens with.
    /// </summary>
    public class TuiLaunchOptions
    {
        /// <summary>
        /// Results folder listed on the home screen.
        /// </summary>
        public string ResultsDirectory { get; set; } = "results";

        /// <summary>
        /// Report to open directly (waffle view), or null for the home screen.
        /// </summary>
        public string? ReportPath { get; set; } = null;

        /// <summary>
        /// The CLI environment (streams and hooks).
        /// </summary>
        public CliEnvironment Env { get; set; } = new CliEnvironment();

        /// <summary>
        /// CLI settings in effect.
        /// </summary>
        public CliSettings Settings { get; set; } = new CliSettings();

        /// <summary>
        /// Folder holding profiles.json and settings.json.
        /// </summary>
        public string ConfigDirectory { get; set; } = "";
    }
}

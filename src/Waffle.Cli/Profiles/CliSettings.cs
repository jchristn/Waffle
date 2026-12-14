namespace Waffle.Cli.Profiles
{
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
        /// Profile preselected in the TUI, or null.
        /// </summary>
        public string? DefaultProfile { get; set; } = null;
    }
}

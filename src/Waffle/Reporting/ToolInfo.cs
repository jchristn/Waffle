namespace Waffle.Reporting
{
    /// <summary>
    /// The Waffle build that produced a report.
    /// </summary>
    public class ToolInfo
    {
        /// <summary>
        /// Always Waffle.
        /// </summary>
        public string Name { get; set; } = "Waffle";

        /// <summary>
        /// Waffle version.
        /// </summary>
        public string Version { get; set; } = "";

        /// <summary>
        /// Git commit of the Waffle build, when known.
        /// </summary>
        public string? Commit { get; set; }
    }
}

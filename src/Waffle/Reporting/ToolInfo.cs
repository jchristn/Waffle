namespace Waffle.Reporting
{
    /// <summary>
    /// The Waffle build that produced a report.
    /// </summary>
    public class ToolInfo
    {
        private string _Name = "Waffle";
        private string _Version = "";

        /// <summary>
        /// Always Waffle.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? "Waffle"; }
        }

        /// <summary>
        /// Waffle version.
        /// </summary>
        public string Version
        {
            get { return _Version; }
            set { _Version = value ?? ""; }
        }

        /// <summary>
        /// Git commit of the Waffle build, when known.
        /// </summary>
        public string? Commit { get; set; }
    }
}

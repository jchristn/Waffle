namespace Waffle.Reporting
{
    /// <summary>
    /// A suite used by a run.
    /// </summary>
    public class SuiteInfo
    {
        /// <summary>
        /// Suite id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Suite version.
        /// </summary>
        public int Version { get; set; } = 0;

        /// <summary>
        /// SHA-256 of the normalized suite file.
        /// </summary>
        public string Sha256 { get; set; } = "";

        /// <summary>
        /// embedded or the folder it came from.
        /// </summary>
        public string Source { get; set; } = "embedded";
    }
}

namespace Waffle.Suites
{
    /// <summary>
    /// A raw suite document from a source, before parsing.
    /// </summary>
    public class SuiteDocument
    {
        /// <summary>
        /// Path within the source, forward slashes, for example honesty/honesty.json.
        /// </summary>
        public string Path { get; set; } = "";

        /// <summary>
        /// File content.
        /// </summary>
        public string Content { get; set; } = "";

        /// <summary>
        /// Source name: embedded, or a folder path.
        /// </summary>
        public string Source { get; set; } = "embedded";
    }
}

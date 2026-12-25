namespace Waffle.Suites
{
    /// <summary>
    /// A raw suite document from a source, before parsing.
    /// </summary>
    public class SuiteDocument
    {
        private string _Path = "";
        private string _Content = "";
        private string _Source = "embedded";

        /// <summary>
        /// Path within the source, forward slashes, for example honesty/honesty.json.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// File content.
        /// </summary>
        public string Content
        {
            get { return _Content; }
            set { _Content = value ?? ""; }
        }

        /// <summary>
        /// Source name: embedded, or a folder path.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = value ?? "embedded"; }
        }
    }
}

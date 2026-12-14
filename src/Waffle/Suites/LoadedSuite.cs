namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// One parsed suite and the documents it can reference (fixtures).
    /// </summary>
    public class LoadedSuite
    {
        /// <summary>
        /// The suite.
        /// </summary>
        public SuiteFile Suite { get; set; } = new SuiteFile();

        /// <summary>
        /// Path of the suite file within its source.
        /// </summary>
        public string Path { get; set; } = "";

        /// <summary>
        /// Source name.
        /// </summary>
        public string Source { get; set; } = "embedded";

        /// <summary>
        /// SHA-256 of the normalized suite file and its fixtures, lowercase hex.
        /// </summary>
        public string Sha256 { get; set; } = "";

        /// <summary>
        /// Fixture documents of the same source, by path.
        /// </summary>
        public Dictionary<string, string> Fixtures { get; set; } = new Dictionary<string, string>();
    }
}

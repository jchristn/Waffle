namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// One parsed suite and the documents it can reference (fixtures).
    /// </summary>
    public class LoadedSuite
    {
        private SuiteFile _Suite = new SuiteFile();
        private string _Path = "";
        private string _Source = "embedded";
        private string _Sha256 = "";
        private Dictionary<string, string> _Fixtures = new Dictionary<string, string>();

        /// <summary>
        /// The suite.
        /// </summary>
        public SuiteFile Suite
        {
            get { return _Suite; }
            set { _Suite = value ?? new SuiteFile(); }
        }

        /// <summary>
        /// Path of the suite file within its source.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Source name.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = value ?? "embedded"; }
        }

        /// <summary>
        /// SHA-256 of the normalized suite file and its fixtures, lowercase hex.
        /// </summary>
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = value ?? ""; }
        }

        /// <summary>
        /// Fixture documents of the same source, by path.
        /// </summary>
        public Dictionary<string, string> Fixtures
        {
            get { return _Fixtures; }
            set { _Fixtures = value ?? new Dictionary<string, string>(); }
        }
    }
}

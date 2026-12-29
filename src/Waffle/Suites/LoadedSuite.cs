namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// One parsed suite and the documents it can reference (fixtures).
    /// </summary>
    public class LoadedSuite
    {
        private SuiteFile _Suite = new SuiteFile();
        private string _Path = "";
        private string _Source = "embedded";
        private string _Sha256 = "";
        private string? _ChangesHash = null;
        private string? _PhrasesHash = null;
        private List<string> _PhrasesSources = new List<string>();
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
        /// SHA-256 of the normalized suite file and its fixtures, lowercase hex. It covers the changes
        /// and the added phrases too, when there are any.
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

        /// <summary>
        /// Ids of the tests that a document with changes replaced, in ordinal order. Empty when none was.
        /// </summary>
        public List<string> ChangedTests
        {
            get { return Changed.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList(); }
        }

        /// <summary>
        /// SHA-256 of the changes, or null when there are none. It does not depend on how they were split into documents.
        /// </summary>
        public string? ChangesHash
        {
            get { return _ChangesHash; }
            internal set { _ChangesHash = value; }
        }

        /// <summary>
        /// SHA-256 of the entries that other sources added to phrase lists which this built-in suite uses, or null when there are
        /// none. They change how its replies are graded.
        /// </summary>
        public string? PhrasesHash
        {
            get { return _PhrasesHash; }
            internal set { _PhrasesHash = value; }
        }

        /// <summary>
        /// Sources of those entries, in ordinal order. Empty when there are none.
        /// </summary>
        public List<string> PhrasesSources
        {
            get { return new List<string>(_PhrasesSources); }
            internal set { _PhrasesSources = Guard.NotNull(value, nameof(value)); }
        }

        // The document of each changed test, by the id of the test.
        internal Dictionary<string, SuiteDocument> Changed { get; } = new Dictionary<string, SuiteDocument>(StringComparer.Ordinal);

        /// <summary>
        /// The suite as a report shows it.
        /// </summary>
        /// <returns>Info.</returns>
        public SuiteInfo ToInfo()
        {
            return new SuiteInfo
            {
                Id = Suite.Id, Version = Suite.Version, Sha256 = Sha256, Source = Source, ChangedTests = ChangedTests, ChangesHash = ChangesHash,
                ChangesSources = Changed.Values.Select(d => d.Source).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal).ToList(),
                PhrasesHash = PhrasesHash, PhrasesSources = PhrasesSources
            };
        }

        // Where a template stands, for messages.
        internal string PlaceOf(string templateId)
        {
            return Changed.TryGetValue(templateId, out SuiteDocument? document) ? document.Source + ": " + document.Path : Source + ": " + Path;
        }
    }
}

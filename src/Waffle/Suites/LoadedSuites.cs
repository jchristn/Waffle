namespace Waffle.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// Suites loaded and validated for a run.
    /// </summary>
    public class LoadedSuites
    {
        private List<LoadedSuite> _Suites = new List<LoadedSuite>();
        private PhraseBook _Phrases = new PhraseBook();
        private Dictionary<string, string> _Corpora = new Dictionary<string, string>();
        private List<SuiteInfo> _Infos = new List<SuiteInfo>();
        private List<ReportMessage> _Messages = new List<ReportMessage>();

        /// <summary>
        /// Parsed suite files with their source documents.
        /// </summary>
        public List<LoadedSuite> Suites
        {
            get { return _Suites; }
            set { _Suites = value ?? new List<LoadedSuite>(); }
        }

        /// <summary>
        /// Phrase lists merged from every source (later sources extend earlier lists).
        /// </summary>
        public PhraseBook Phrases
        {
            get { return _Phrases; }
            set { _Phrases = value ?? new PhraseBook(); }
        }

        /// <summary>
        /// Corpus documents (corpora folder) by path.
        /// </summary>
        public Dictionary<string, string> Corpora
        {
            get { return _Corpora; }
            set { _Corpora = value ?? new Dictionary<string, string>(); }
        }

        /// <summary>
        /// Suite infos for the report.
        /// </summary>
        public List<SuiteInfo> Infos
        {
            get { return _Infos; }
            set { _Infos = value ?? new List<SuiteInfo>(); }
        }

        /// <summary>
        /// Notes about the load that a report shows as warnings, for example changes that were made for another version of a suite.
        /// Null becomes empty; an entry must not be null.
        /// </summary>
        /// <exception cref="ArgumentException">An entry is null.</exception>
        public List<ReportMessage> Messages
        {
            get { return _Messages; }
            set { _Messages = value == null ? new List<ReportMessage>() : Guard.NoNulls(value); }
        }

        /// <summary>
        /// SHA-256 of the changes of all suites together, or null when no suite was changed.
        /// </summary>
        public string? ChangesHash
        {
            get
            {
                List<string> lines = Suites.Where(s => s.ChangesHash != null).Select(s => s.Suite.Id + " " + s.ChangesHash).OrderBy(l => l, StringComparer.Ordinal).ToList();
                return lines.Count < 1 ? null : SuiteLoader.Digest(String.Join("\n", lines));
            }
        }

        // The entries of phrase lists, by where they came from.
        internal AddedPhrases AddedPhrases { get; } = new AddedPhrases();

        // Changes that were read and wait until every source is, by document.
        internal List<PendingChanges> Pending { get; } = new List<PendingChanges>();
    }
}

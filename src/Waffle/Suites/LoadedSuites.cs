namespace Waffle.Suites
{
    using System.Collections.Generic;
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
    }
}

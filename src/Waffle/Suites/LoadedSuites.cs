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
        /// <summary>
        /// Parsed suite files with their source documents.
        /// </summary>
        public List<LoadedSuite> Suites { get; set; } = new List<LoadedSuite>();

        /// <summary>
        /// Phrase lists merged from every source (later sources extend earlier lists).
        /// </summary>
        public PhraseBook Phrases { get; set; } = new PhraseBook();

        /// <summary>
        /// Corpus documents (corpora folder) by path.
        /// </summary>
        public Dictionary<string, string> Corpora { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// Suite infos for the report.
        /// </summary>
        public List<SuiteInfo> Infos { get; set; } = new List<SuiteInfo>();
    }
}

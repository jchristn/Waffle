namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// A suite file: a versioned set of case templates for one dimension.
    /// </summary>
    public class SuiteFile
    {
        /// <summary>
        /// Suite format version. Currently 1.
        /// </summary>
        public int SchemaVersion { get; set; } = 1;

        /// <summary>
        /// Suite id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Suite version. Raise it whenever a prompt, parameter or check changes, so results from different versions are never pooled. Must be at least 1.
        /// </summary>
        public int Version { get; set; } = 0;

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension { get; set; } = "";

        /// <summary>
        /// What the suite covers.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Case templates.
        /// </summary>
        public List<CaseTemplate> Templates { get; set; } = new List<CaseTemplate>();
    }
}

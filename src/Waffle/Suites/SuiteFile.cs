namespace Waffle.Suites
{
    using System.Collections.Generic;

    /// <summary>
    /// A suite file: a versioned set of case templates for one dimension.
    /// </summary>
    public class SuiteFile
    {
        private int _SchemaVersion = 1;
        private string _Id = "";
        private int _Version = 0;
        private string _Dimension = "";
        private List<CaseTemplate> _Templates = new List<CaseTemplate>();

        /// <summary>
        /// Suite format version. Currently 1.
        /// </summary>
        public int SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Suite id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Suite version. Raise it whenever a prompt, parameter or check changes, so results from different versions are never pooled. Must be at least 1.
        /// </summary>
        public int Version
        {
            get { return _Version; }
            set { _Version = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// What the suite covers.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Case templates.
        /// </summary>
        public List<CaseTemplate> Templates
        {
            get { return _Templates; }
            set { _Templates = value ?? new List<CaseTemplate>(); }
        }
    }
}

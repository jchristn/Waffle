namespace Waffle.Journaling
{
    using System;
    using System.Collections.Generic;
    using Waffle.Performance;
    using Waffle.Reporting;

    /// <summary>
    /// What a run set out to do, as far as resuming it needs to know.
    /// </summary>
    public class RunJournalPlan
    {
        private string _RunId = "";
        private string _WaffleVersion = "";
        private string _ConfigurationHash = "";
        private List<string> _Configuration = new List<string>();
        private List<SuiteInfo> _Suites = new List<SuiteInfo>();
        private int _Trials = 0;
        private Dictionary<string, string> _HostData = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Run id. The resumed run keeps it.
        /// Null becomes empty.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Waffle version that wrote the journal.
        /// Null becomes empty.
        /// </summary>
        public string WaffleVersion
        {
            get { return _WaffleVersion; }
            set { _WaffleVersion = value ?? ""; }
        }

        /// <summary>
        /// When the run started, in UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Seed.
        /// Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Configuration hash.
        /// Null becomes empty.
        /// </summary>
        public string ConfigurationHash
        {
            get { return _ConfigurationHash; }
            set { _ConfigurationHash = value ?? ""; }
        }

        /// <summary>
        /// The name=value lines behind the configuration hash, used to say what differs.
        /// Null becomes empty.
        /// </summary>
        public List<string> Configuration
        {
            get { return _Configuration; }
            set { _Configuration = value ?? new List<string>(); }
        }

        /// <summary>
        /// Suites and their hashes.
        /// Null becomes empty.
        /// </summary>
        public List<SuiteInfo> Suites
        {
            get { return _Suites; }
            set { _Suites = value ?? new List<SuiteInfo>(); }
        }

        /// <summary>
        /// Trials planned.
        /// Clamped to 0 or more.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The context window that decided which cases fit, or null when it is not known. A resumed run uses it again.
        /// </summary>
        public ContextWindowFinding? ContextWindow { get; set; }

        /// <summary>
        /// Data the host needs to build the request again, not interpreted by Waffle. Must not contain secrets.
        /// Null becomes empty.
        /// </summary>
        public Dictionary<string, string> HostData
        {
            get { return _HostData; }
            set { _HostData = value ?? new Dictionary<string, string>(StringComparer.Ordinal); }
        }
    }
}

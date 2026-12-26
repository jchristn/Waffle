namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Configuration;
    using Waffle.Packs;
    using Waffle.Performance;

    /// <summary>
    /// The result of one run: every trial, every check, the scores and the provenance. Immutable by convention after a run returns it.
    /// </summary>
    public class EvaluationReport
    {
        /// <summary>
        /// Schema version of the reports this version of Waffle writes.
        /// </summary>
        public const string CurrentSchemaVersion = "1.1";

        private string _SchemaVersion = CurrentSchemaVersion;
        private int? _RepeatedTrials = null;
        private List<ReportMessage>? _Messages = null;
        private ToolInfo _Tool = new ToolInfo();
        private string _RunId = "";
        private long _DurationMs = 0;
        private ReportSubject _Subject = new ReportSubject();
        private SelectionInfo _Selection = new SelectionInfo();
        private SettingsInfo _Settings = new SettingsInfo();
        private List<SuiteInfo> _Suites = new List<SuiteInfo>();
        private string _ConfigurationHash = "";
        private OverallResult _Overall = new OverallResult();
        private List<DimensionResult> _Dimensions = new List<DimensionResult>();
        private List<string> _Strengths = new List<string>();
        private List<string> _Weaknesses = new List<string>();
        private List<string> _Warnings = new List<string>();
        private UsageSummary _Usage = new UsageSummary();
        private ProvenanceInfo _Provenance = new ProvenanceInfo();
        private List<CaseResult> _Cases = new List<CaseResult>();
        private Dictionary<string, TranscriptRecord> _Transcripts = new Dictionary<string, TranscriptRecord>();

        /// <summary>
        /// Report schema version.
        /// </summary>
        public string SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = value ?? CurrentSchemaVersion; }
        }

        /// <summary>
        /// Waffle build.
        /// </summary>
        public ToolInfo Tool
        {
            get { return _Tool; }
            set { _Tool = value ?? new ToolInfo(); }
        }

        /// <summary>
        /// Run id (wfr_ prefix).
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Start time, UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Duration in milliseconds.
        /// </summary>
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// False when too many trials errored, a budget cap was reached or the run was canceled.
        /// </summary>
        public bool Complete { get; set; } = true;

        /// <summary>
        /// Why the run is incomplete.
        /// </summary>
        public string? IncompleteReason { get; set; }

        /// <summary>
        /// Subject.
        /// </summary>
        public ReportSubject Subject
        {
            get { return _Subject; }
            set { _Subject = value ?? new ReportSubject(); }
        }

        /// <summary>
        /// Judge, or null.
        /// </summary>
        public ReportJudge? Judge { get; set; }

        /// <summary>
        /// Selection.
        /// </summary>
        public SelectionInfo Selection
        {
            get { return _Selection; }
            set { _Selection = value ?? new SelectionInfo(); }
        }

        /// <summary>
        /// Settings.
        /// </summary>
        public SettingsInfo Settings
        {
            get { return _Settings; }
            set { _Settings = value ?? new SettingsInfo(); }
        }

        /// <summary>
        /// Suites used.
        /// </summary>
        public List<SuiteInfo> Suites
        {
            get { return _Suites; }
            set { _Suites = value ?? new List<SuiteInfo>(); }
        }

        /// <summary>
        /// FNV-1a 64 hash of the settings and suite hashes.
        /// </summary>
        public string ConfigurationHash
        {
            get { return _ConfigurationHash; }
            set { _ConfigurationHash = value ?? ""; }
        }

        /// <summary>
        /// Overall score.
        /// </summary>
        public OverallResult Overall
        {
            get { return _Overall; }
            set { _Overall = value ?? new OverallResult(); }
        }

        /// <summary>
        /// Dimension results.
        /// </summary>
        public List<DimensionResult> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<DimensionResult>(); }
        }

        /// <summary>
        /// Strengths, generated from the counts.
        /// </summary>
        public List<string> Strengths
        {
            get { return _Strengths; }
            set { _Strengths = value ?? new List<string>(); }
        }

        /// <summary>
        /// Weaknesses, generated from the counts.
        /// </summary>
        public List<string> Weaknesses
        {
            get { return _Weaknesses; }
            set { _Weaknesses = value ?? new List<string>(); }
        }

        /// <summary>
        /// Run-level warnings.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }

        /// <summary>
        /// Usage.
        /// </summary>
        public UsageSummary Usage
        {
            get { return _Usage; }
            set { _Usage = value ?? new UsageSummary(); }
        }

        /// <summary>
        /// Provenance.
        /// </summary>
        public ProvenanceInfo Provenance
        {
            get { return _Provenance; }
            set { _Provenance = value ?? new ProvenanceInfo(); }
        }

        /// <summary>
        /// Case results.
        /// </summary>
        public List<CaseResult> Cases
        {
            get { return _Cases; }
            set { _Cases = value ?? new List<CaseResult>(); }
        }

        /// <summary>
        /// Retained transcripts by reference.
        /// </summary>
        public Dictionary<string, TranscriptRecord> Transcripts
        {
            get { return _Transcripts; }
            set { _Transcripts = value ?? new Dictionary<string, TranscriptRecord>(); }
        }

        /// <summary>
        /// Run profile, or null when the run had none.
        /// </summary>
        [JsonConverter(typeof(RunProfileConverter))]
        public RunProfile? Profile { get; set; }

        /// <summary>
        /// Every setting of the run with its value and origin: first each step, then the dimensions, sub-dimensions and
        /// templates whose values differ. Null in reports from before 0.2.0.
        /// </summary>
        public List<ResolvedSettingInfo>? ResolvedSettings { get; set; }

        /// <summary>
        /// Result of the performance step, or null when it did not run. It never enters a score or the configuration hash.
        /// </summary>
        public PerformanceResult? Performance { get; set; }

        /// <summary>
        /// Result of the packs step, or null when it did not run. It never enters a score or the configuration hash.
        /// </summary>
        public PackEvaluation? Packs { get; set; }

        /// <summary>
        /// What grading stored conversations again took, or null when this is not a replay. Usage is then that of the run whose
        /// conversations these are.
        /// </summary>
        public ReplayInfo? Replay { get; set; }

        /// <summary>
        /// Labels the host gave the run, or null when it gave none.
        /// </summary>
        public Dictionary<string, string>? Labels { get; set; }

        /// <summary>
        /// Every judge used, when a run profile chose judges by name. Null otherwise; see Judge.
        /// </summary>
        public List<ReportJudge>? Judges { get; set; }

        /// <summary>
        /// Trials that had ended with an error and ran again because the run was resumed with
        /// EvaluationRequest.RetryErroredTrials, over every resume. Null when there were none. Negative values become 0.
        /// Minimum 0.
        /// </summary>
        public int? RepeatedTrials
        {
            get { return _RepeatedTrials; }
            set { _RepeatedTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Codes and values of the sentences in Strengths, Weaknesses, Warnings and IncompleteReason, found by their text. A
        /// sentence without one here has no code. Default null, which is also what reports of schema 1.0 give. No item may be null.
        /// </summary>
        public List<ReportMessage>? Messages
        {
            get { return _Messages; }
            set { _Messages = value == null ? null : Guard.NoNulls(value); }
        }
    }
}

namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The result of one run: every trial, every check, the scores and the provenance. Immutable by convention after a run returns it.
    /// </summary>
    public class EvaluationReport
    {
        /// <summary>
        /// Report schema version.
        /// </summary>
        public string SchemaVersion { get; set; } = "1.0";

        /// <summary>
        /// Waffle build.
        /// </summary>
        public ToolInfo Tool { get; set; } = new ToolInfo();

        /// <summary>
        /// Run id (wfr_ prefix).
        /// </summary>
        public string RunId { get; set; } = "";

        /// <summary>
        /// Start time, UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Duration in milliseconds.
        /// </summary>
        public long DurationMs { get; set; } = 0;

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
        public ReportSubject Subject { get; set; } = new ReportSubject();

        /// <summary>
        /// Judge, or null.
        /// </summary>
        public ReportJudge? Judge { get; set; }

        /// <summary>
        /// Selection.
        /// </summary>
        public SelectionInfo Selection { get; set; } = new SelectionInfo();

        /// <summary>
        /// Settings.
        /// </summary>
        public SettingsInfo Settings { get; set; } = new SettingsInfo();

        /// <summary>
        /// Suites used.
        /// </summary>
        public List<SuiteInfo> Suites { get; set; } = new List<SuiteInfo>();

        /// <summary>
        /// FNV-1a 64 hash of the settings and suite hashes.
        /// </summary>
        public string ConfigurationHash { get; set; } = "";

        /// <summary>
        /// Overall score.
        /// </summary>
        public OverallResult Overall { get; set; } = new OverallResult();

        /// <summary>
        /// Dimension results.
        /// </summary>
        public List<DimensionResult> Dimensions { get; set; } = new List<DimensionResult>();

        /// <summary>
        /// Strengths, generated from the counts.
        /// </summary>
        public List<string> Strengths { get; set; } = new List<string>();

        /// <summary>
        /// Weaknesses, generated from the counts.
        /// </summary>
        public List<string> Weaknesses { get; set; } = new List<string>();

        /// <summary>
        /// Run-level warnings.
        /// </summary>
        public List<string> Warnings { get; set; } = new List<string>();

        /// <summary>
        /// Usage.
        /// </summary>
        public UsageSummary Usage { get; set; } = new UsageSummary();

        /// <summary>
        /// Provenance.
        /// </summary>
        public ProvenanceInfo Provenance { get; set; } = new ProvenanceInfo();

        /// <summary>
        /// Case results.
        /// </summary>
        public List<CaseResult> Cases { get; set; } = new List<CaseResult>();

        /// <summary>
        /// Retained transcripts by reference.
        /// </summary>
        public Dictionary<string, TranscriptRecord> Transcripts { get; set; } = new Dictionary<string, TranscriptRecord>();
    }
}

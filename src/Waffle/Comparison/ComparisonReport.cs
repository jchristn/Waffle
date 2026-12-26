namespace Waffle.Comparison
{
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// The result of comparing two reports.
    /// </summary>
    public class ComparisonReport
    {
        private string _SchemaVersion = "1.0";
        private string _BaselineRunId = "";
        private string _CandidateRunId = "";
        private string _BaselineModel = "";
        private string _CandidateModel = "";
        private ComparisonOptions _Options = new ComparisonOptions();
        private List<DimensionComparison> _Dimensions = new List<DimensionComparison>();
        private List<DimensionComparison> _SubDimensions = new List<DimensionComparison>();
        private List<string> _UnmatchedCases = new List<string>();
        private List<ChangedCase> _ChangedCases = new List<ChangedCase>();
        private int _NeededChanges = 0;
        private List<string> _Warnings = new List<string>();
        private List<ReportMessage> _Messages = new List<ReportMessage>();
        private List<SettingDifference> _SettingDifferences = new List<SettingDifference>();
        private string _Result = "PASS";

        /// <summary>
        /// Comparison schema version.
        /// </summary>
        public string SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = value ?? "1.0"; }
        }

        /// <summary>
        /// Baseline run id.
        /// </summary>
        public string BaselineRunId
        {
            get { return _BaselineRunId; }
            set { _BaselineRunId = value ?? ""; }
        }

        /// <summary>
        /// Candidate run id.
        /// </summary>
        public string CandidateRunId
        {
            get { return _CandidateRunId; }
            set { _CandidateRunId = value ?? ""; }
        }

        /// <summary>
        /// Baseline model.
        /// </summary>
        public string BaselineModel
        {
            get { return _BaselineModel; }
            set { _BaselineModel = value ?? ""; }
        }

        /// <summary>
        /// Candidate model.
        /// </summary>
        public string CandidateModel
        {
            get { return _CandidateModel; }
            set { _CandidateModel = value ?? ""; }
        }

        /// <summary>
        /// Options used.
        /// </summary>
        public ComparisonOptions Options
        {
            get { return _Options; }
            set { _Options = value ?? new ComparisonOptions(); }
        }

        /// <summary>
        /// Per-dimension comparisons.
        /// </summary>
        public List<DimensionComparison> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<DimensionComparison>(); }
        }

        /// <summary>
        /// Per-sub-dimension comparisons.
        /// </summary>
        public List<DimensionComparison> SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = value ?? new List<DimensionComparison>(); }
        }

        /// <summary>
        /// Case ids present in only one report.
        /// </summary>
        public List<string> UnmatchedCases
        {
            get { return _UnmatchedCases; }
            set { _UnmatchedCases = value ?? new List<string>(); }
        }

        /// <summary>
        /// Matched cases whose scores differ, by dimension and case id.
        /// Null becomes empty.
        /// </summary>
        public List<ChangedCase> ChangedCases
        {
            get { return _ChangedCases; }
            set { _ChangedCases = value ?? new List<ChangedCase>(); }
        }

        /// <summary>
        /// Fewest cases that have to change, all in one direction, before the sign test can call a change significant: 6 with the
        /// default Alpha. More are needed when some change in the other direction. Default 0, which means unknown or that no
        /// number is enough. Minimum 0: a smaller value becomes 0.
        /// </summary>
        public int NeededChanges
        {
            get { return _NeededChanges; }
            set { _NeededChanges = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Warnings, for example differing suite versions.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }

        /// <summary>
        /// The warnings with their codes and values, so that they can be shown in another language.
        /// Null becomes empty.
        /// </summary>
        public List<ReportMessage> Messages
        {
            get { return _Messages; }
            set { _Messages = value ?? new List<ReportMessage>(); }
        }

        /// <summary>
        /// True when any dimension regressed.
        /// </summary>
        public bool Regression { get; set; } = false;

        /// <summary>
        /// PASS or REGRESSION.
        /// </summary>
        public string Result
        {
            get { return _Result; }
            set { _Result = value ?? "PASS"; }
        }

        /// <summary>
        /// Settings that differ between the reports.
        /// Null becomes empty.
        /// </summary>
        public List<SettingDifference> SettingDifferences
        {
            get { return _SettingDifferences; }
            set { _SettingDifferences = value ?? new List<SettingDifference>(); }
        }
    }
}

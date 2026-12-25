namespace Waffle
{
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Reporting;

    /// <summary>
    /// What a run would do: the cases and an estimate. Used by dry runs and by stub models in tests.
    /// </summary>
    public class EvaluationPlan
    {
        private List<string> _Dimensions = new List<string>();
        private List<PlannedCase> _Cases = new List<PlannedCase>();
        private List<SuiteInfo> _Suites = new List<SuiteInfo>();
        private int _ApplicableCases = 0;
        private int _Trials = 0;
        private long _EstimatedRequests = 0;
        private long _EstimatedInputTokens = 0;
        private long _EstimatedOutputTokens = 0;
        private decimal? _EstimatedCostUsd = null;
        private List<string> _Warnings = new List<string>();
        private List<ReportMessage>? _Messages = null;
        private List<ResolvedSettingInfo> _Settings = new List<ResolvedSettingInfo>();

        /// <summary>
        /// Seed in effect.
        /// Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Dimensions selected.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<string>(); }
        }

        /// <summary>
        /// Cases.
        /// </summary>
        public List<PlannedCase> Cases
        {
            get { return _Cases; }
            set { _Cases = value ?? new List<PlannedCase>(); }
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
        /// Applicable cases.
        /// </summary>
        public int ApplicableCases
        {
            get { return _ApplicableCases; }
            set { _ApplicableCases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that would run.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated requests (one per turn, more for tool loops).
        /// </summary>
        public long EstimatedRequests
        {
            get { return _EstimatedRequests; }
            set { _EstimatedRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated input tokens.
        /// </summary>
        public long EstimatedInputTokens
        {
            get { return _EstimatedInputTokens; }
            set { _EstimatedInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated output tokens.
        /// </summary>
        public long EstimatedOutputTokens
        {
            get { return _EstimatedOutputTokens; }
            set { _EstimatedOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost, when prices were given.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Notes about the plan, for example a dimension whose templates could not reach the case target.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = value ?? new List<string>(); }
        }

        /// <summary>
        /// Codes and values of the sentences in Warnings, found by their text. Default null: none has a code. No item may be null.
        /// </summary>
        public List<ReportMessage>? Messages
        {
            get { return _Messages; }
            set { _Messages = value == null ? null : Guard.NoNulls(value); }
        }

        /// <summary>
        /// Every setting with its value and origin: first each step, then the dimensions, sub-dimensions and templates whose
        /// values differ.
        /// Null becomes empty.
        /// </summary>
        public List<ResolvedSettingInfo> Settings
        {
            get { return _Settings; }
            set { _Settings = value ?? new List<ResolvedSettingInfo>(); }
        }
    }
}

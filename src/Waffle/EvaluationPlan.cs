namespace Waffle
{
    using System.Collections.Generic;
    using Waffle.Configuration;
    using Waffle.Performance;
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
        private long _JudgedChecks = 0;
        private long _EstimatedJudgeRequests = 0;
        private long _EstimatedJudgeInputTokens = 0;
        private long _EstimatedJudgeOutputTokens = 0;
        private decimal? _EstimatedJudgeCostUsd = null;
        private List<string> _Warnings = new List<string>();
        private List<ReportMessage>? _Messages = null;
        private List<ResolvedSettingInfo> _Settings = new List<ResolvedSettingInfo>();

        /// <summary>
        /// The context window that the endpoint reports for the model, or null when it reports none. Cases that do not fit are not
        /// applicable. Of a model that is not loaded, only the most it supports may be known, and the run can then leave out more.
        /// </summary>
        public ContextWindowFinding? ContextWindow { get; set; }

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
        /// Checks of the selected cases that only a judge can decide, also those of cases that are left out because no judge is set.
        /// Without a judge they are not graded. Negative values become 0.
        /// </summary>
        public long JudgedChecks
        {
            get { return _JudgedChecks; }
            set { _JudgedChecks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated requests to the judge: one for each vote on each judged check. They are no part of EstimatedRequests.
        /// Negative values become 0.
        /// </summary>
        public long EstimatedJudgeRequests
        {
            get { return _EstimatedJudgeRequests; }
            set { _EstimatedJudgeRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated input tokens of the judge. They are no part of EstimatedInputTokens. Negative values become 0.
        /// </summary>
        public long EstimatedJudgeInputTokens
        {
            get { return _EstimatedJudgeInputTokens; }
            set { _EstimatedJudgeInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated output tokens of the judge. They are no part of EstimatedOutputTokens. Negative values become 0.
        /// </summary>
        public long EstimatedJudgeOutputTokens
        {
            get { return _EstimatedJudgeOutputTokens; }
            set { _EstimatedJudgeOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of the judge at its own prices, or null when nothing is judged or the prices of a judge are not
        /// known. It is no part of EstimatedCostUsd. Default null. Negative values become 0.
        /// </summary>
        public decimal? EstimatedJudgeCostUsd
        {
            get { return _EstimatedJudgeCostUsd; }
            set { _EstimatedJudgeCostUsd = Guard.AtLeastZero(value); }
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

namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// What a run would do.
    /// </summary>
    public class RunPlanResponse
    {
        private List<string> _Selection = new List<string>();
        private List<ResolvedSetting> _Settings = new List<ResolvedSetting>();
        private List<RunPlanDimension> _Dimensions = new List<RunPlanDimension>();
        private int _Cases = 0;
        private int _ApplicableCases = 0;
        private long _Trials = 0;
        private long _EstimatedRequests = 0;
        private long _EstimatedInputTokens = 0;
        private long _EstimatedOutputTokens = 0;
        private decimal? _EstimatedCostUsd = null;
        private long _EstimatedJudgeRequests = 0;
        private long _EstimatedJudgeInputTokens = 0;
        private long _EstimatedJudgeOutputTokens = 0;
        private decimal? _EstimatedJudgeCostUsd = null;
        private FactoryTestsEnum _FactoryTests = FactoryTestsEnum.Original;
        private List<ChangedTest> _ChangedTests = new List<ChangedTest>();
        private List<string> _Warnings = new List<string>();
        private List<RunMessage> _Messages = new List<RunMessage>();
        private List<RunExecutorOption> _Executors = new List<RunExecutorOption>();

        /// <summary>
        /// Selected dimensions.
        /// </summary>
        public List<string> Selection
        {
            get { return _Selection; }
            set { _Selection = Require.NoNulls(value); }
        }

        /// <summary>
        /// Resolved settings, at most 1,000.
        /// </summary>
        public List<ResolvedSetting> Settings
        {
            get { return _Settings; }
            set { _Settings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Size by dimension.
        /// </summary>
        public List<RunPlanDimension> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = Require.NoNulls(value); }
        }

        /// <summary>
        /// Cases.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases the subject can run.
        /// </summary>
        public int ApplicableCases
        {
            get { return _ApplicableCases; }
            set { _ApplicableCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials.
        /// </summary>
        public long Trials
        {
            get { return _Trials; }
            set { _Trials = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated requests.
        /// </summary>
        public long EstimatedRequests
        {
            get { return _EstimatedRequests; }
            set { _EstimatedRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated input tokens.
        /// </summary>
        public long EstimatedInputTokens
        {
            get { return _EstimatedInputTokens; }
            set { _EstimatedInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated output tokens.
        /// </summary>
        public long EstimatedOutputTokens
        {
            get { return _EstimatedOutputTokens; }
            set { _EstimatedOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost, when the subject has prices.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Estimated requests to the judge. The other estimates leave them out. Minimum 0. Default 0.
        /// </summary>
        public long EstimatedJudgeRequests
        {
            get { return _EstimatedJudgeRequests; }
            set { _EstimatedJudgeRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated input tokens of the judge. Minimum 0. Default 0.
        /// </summary>
        public long EstimatedJudgeInputTokens
        {
            get { return _EstimatedJudgeInputTokens; }
            set { _EstimatedJudgeInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated output tokens of the judge. Minimum 0. Default 0.
        /// </summary>
        public long EstimatedJudgeOutputTokens
        {
            get { return _EstimatedJudgeOutputTokens; }
            set { _EstimatedJudgeOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of the judge in US dollars, or null when nothing is judged or its prices are not known. Minimum 0. Default null.
        /// </summary>
        public decimal? EstimatedJudgeCostUsd
        {
            get { return _EstimatedJudgeCostUsd; }
            set { _EstimatedJudgeCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// What the performance step would send, or null when it does not run. The other estimates leave it out.
        /// </summary>
        public RunPlanPerformance? Performance { get; set; }

        /// <summary>
        /// What the packs step would do, or null when the run names no pack. The other counts leave it out, and there is no
        /// estimate of its tokens and cost, because an agent decides itself how many requests it sends.
        /// </summary>
        public RunPlanPacks? Packs { get; set; }

        /// <summary>
        /// Warnings.
        /// </summary>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Require.NoNulls(value); }
        }

        /// <summary>
        /// Codes and values of the warnings, matched by equal text. A warning without a code has no entry.
        /// </summary>
        public List<RunMessage> Messages
        {
            get { return _Messages; }
            set { _Messages = Require.NoNulls(value); }
        }

        /// <summary>
        /// Executors, at most 100.
        /// </summary>
        public List<RunExecutorOption> Executors
        {
            get { return _Executors; }
            set { _Executors = Require.NoNulls(value); }
        }

        /// <summary>
        /// Version of the tests that ship with Waffle that the run would use.
        /// </summary>
        public FactoryTestsEnum FactoryTests
        {
            get { return _FactoryTests; }
            set { _FactoryTests = Require.Defined(value); }
        }

        /// <summary>
        /// Tests that ship with Waffle, are part of the selection and are changed or off. Empty with <c>original</c>.
        /// </summary>
        public List<ChangedTest> ChangedTests
        {
            get { return _ChangedTests; }
            set { _ChangedTests = Require.NoNulls(value); }
        }
    }
}

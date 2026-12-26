namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Usage of a run.
    /// </summary>
    public class RunUsage
    {
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _JudgeRequests = 0;
        private decimal? _EstimatedCostUsd = null;
        private long _MeasurementRequests = 0;
        private long _MeasurementInputTokens = 0;
        private long _MeasurementOutputTokens = 0;
        private decimal? _MeasurementCostUsd = null;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private long _PackRequests = 0;
        private long _PackInputTokens = 0;
        private long _PackOutputTokens = 0;
        private decimal? _PackCostUsd = null;
        private long _EarlierRequests = 0;
        private long _EarlierInputTokens = 0;
        private long _EarlierOutputTokens = 0;
        private decimal? _EarlierCostUsd = null;
        private long _EarlierJudgeRequests = 0;
        private long _EarlierJudgeInputTokens = 0;
        private long _EarlierJudgeOutputTokens = 0;
        private decimal? _EarlierCostWithoutJudgeUsd = null;
        private long _TotalTokens = 0;
        private decimal? _TotalCostUsd = null;
        private long _TotalRequests = 0;
        private long _TotalRequestsWithoutJudge = 0;
        private long _TotalTokensWithoutJudge = 0;
        private decimal? _TotalCostWithoutJudgeUsd = null;
        private List<UsageGroup> _ByDimension = new List<UsageGroup>();
        private List<UsageGroup> _ByTemplate = new List<UsageGroup>();
        private List<UsageGroup> _ByPurpose = new List<UsageGroup>();

        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Judge requests.
        /// </summary>
        public long JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether some counts are estimates.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Estimated cost in US dollars.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Requests of the performance step. They are not among <see cref="Requests"/>. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementRequests
        {
            get { return _MeasurementRequests; }
            set { _MeasurementRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the performance step. They are not among <see cref="InputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementInputTokens
        {
            get { return _MeasurementInputTokens; }
            set { _MeasurementInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the performance step. They are not among <see cref="OutputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long MeasurementOutputTokens
        {
            get { return _MeasurementOutputTokens; }
            set { _MeasurementOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of the performance step in US dollars, or null when it is not known. It is not part of <see cref="EstimatedCostUsd"/>. Minimum 0. Default null.
        /// </summary>
        public decimal? MeasurementCostUsd
        {
            get { return _MeasurementCostUsd; }
            set { _MeasurementCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Input tokens of the judge, or null when none were measured. They are not among <see cref="InputTokens"/>. Minimum 0. Default null.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the judge, or null when none were measured. They are not among <see cref="OutputTokens"/>. Minimum 0. Default null.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is not part of <see cref="EstimatedCostUsd"/>. Minimum 0. Default null.
        /// </summary>
        public decimal? JudgeCostUsd
        {
            get { return _JudgeCostUsd; }
            set { _JudgeCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Requests of task packs that the subject reported. They are not among <see cref="Requests"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackRequests
        {
            get { return _PackRequests; }
            set { _PackRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of task packs. They are not among <see cref="InputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackInputTokens
        {
            get { return _PackInputTokens; }
            set { _PackInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of task packs. They are not among <see cref="OutputTokens"/>. Minimum 0. Default 0.
        /// </summary>
        public long PackOutputTokens
        {
            get { return _PackOutputTokens; }
            set { _PackOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of task packs in US dollars, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? PackCostUsd
        {
            get { return _PackCostUsd; }
            set { _PackCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Requests of parts of the run that were given up because it started over, those to the judge included. Minimum 0. Default 0.
        /// </summary>
        public long EarlierRequests
        {
            get { return _EarlierRequests; }
            set { _EarlierRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of parts of the run that were given up, those of the judge included. Minimum 0. Default 0.
        /// </summary>
        public long EarlierInputTokens
        {
            get { return _EarlierInputTokens; }
            set { _EarlierInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of parts of the run that were given up, those of the judge included. Minimum 0. Default 0.
        /// </summary>
        public long EarlierOutputTokens
        {
            get { return _EarlierOutputTokens; }
            set { _EarlierOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of parts of the run that were given up in US dollars, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? EarlierCostUsd
        {
            get { return _EarlierCostUsd; }
            set { _EarlierCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Those of <see cref="EarlierRequests"/> that went to the judge. Minimum 0. Default 0.
        /// </summary>
        public long EarlierJudgeRequests
        {
            get { return _EarlierJudgeRequests; }
            set { _EarlierJudgeRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Those of <see cref="EarlierInputTokens"/> that the judge used. Minimum 0. Default 0.
        /// </summary>
        public long EarlierJudgeInputTokens
        {
            get { return _EarlierJudgeInputTokens; }
            set { _EarlierJudgeInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Those of <see cref="EarlierOutputTokens"/> that the judge used. Minimum 0. Default 0.
        /// </summary>
        public long EarlierJudgeOutputTokens
        {
            get { return _EarlierJudgeOutputTokens; }
            set { _EarlierJudgeOutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of parts of the run that were given up in US dollars, without the judge, or null when it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? EarlierCostWithoutJudgeUsd
        {
            get { return _EarlierCostWithoutJudgeUsd; }
            set { _EarlierCostWithoutJudgeUsd = Require.Money(value); }
        }

        /// <summary>
        /// All tokens of the run, as its record has them. Minimum 0. Default 0.
        /// </summary>
        public long TotalTokens
        {
            get { return _TotalTokens; }
            set { _TotalTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of all of it in US dollars, or null when a part of it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? TotalCostUsd
        {
            get { return _TotalCostUsd; }
            set { _TotalCostUsd = Require.Money(value); }
        }

        /// <summary>
        /// All requests of the run: those of the cases, the performance step, the task packs, the judge and of parts that were given up. Minimum 0. Default 0.
        /// </summary>
        public long TotalRequests
        {
            get { return _TotalRequests; }
            set { _TotalRequests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <see cref="TotalRequests"/> without those to the judge. Minimum 0. Default 0.
        /// </summary>
        public long TotalRequestsWithoutJudge
        {
            get { return _TotalRequestsWithoutJudge; }
            set { _TotalRequestsWithoutJudge = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <see cref="TotalTokens"/> without those of the judge. Minimum 0. Default 0.
        /// </summary>
        public long TotalTokensWithoutJudge
        {
            get { return _TotalTokensWithoutJudge; }
            set { _TotalTokensWithoutJudge = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost of everything but the judge in US dollars, or null when a part of it is not known. Minimum 0. Default null.
        /// </summary>
        public decimal? TotalCostWithoutJudgeUsd
        {
            get { return _TotalCostWithoutJudgeUsd; }
            set { _TotalCostWithoutJudgeUsd = Require.Money(value); }
        }

        /// <summary>
        /// Usage of trials by dimension, at most 100.
        /// </summary>
        public List<UsageGroup> ByDimension
        {
            get { return _ByDimension; }
            set { _ByDimension = Require.NoNulls(value); }
        }

        /// <summary>
        /// Usage of trials by template, the 100 largest.
        /// </summary>
        public List<UsageGroup> ByTemplate
        {
            get { return _ByTemplate; }
            set { _ByTemplate = Require.NoNulls(value); }
        }

        /// <summary>
        /// Usage of model requests by purpose. Empty when requests were not recorded.
        /// </summary>
        public List<UsageGroup> ByPurpose
        {
            get { return _ByPurpose; }
            set { _ByPurpose = Require.NoNulls(value); }
        }
    }
}

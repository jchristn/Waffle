namespace Waffle.Server.Core.Results
{
    /// <summary>
    /// What the profile of a model needs of one trial.
    /// </summary>
    internal sealed class ProfileTrial
    {
        private string _SubDimension = "";
        private string _Template = "";
        private double _Score = 0;
        private double? _AnswerMs = null;
        private double? _FirstOutputMs = null;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long? _ReasoningTokens = null;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _ChecksTotal = 0;
        private long _ChecksPassed = 0;
        private decimal? _CostUsd = null;

        /// <summary>
        /// Run of the trial.
        /// </summary>
        internal string RunId { get; }

        /// <summary>
        /// Case of the trial.
        /// </summary>
        internal string CaseId { get; }

        /// <summary>
        /// Dimension of the case.
        /// </summary>
        internal string Dimension { get; }

        /// <summary>
        /// Whether the trial was graded. The others ended with an error. Default false.
        /// </summary>
        internal bool Graded { get; set; } = false;

        /// <summary>
        /// Sub-dimension. Null becomes empty. Default empty.
        /// </summary>
        internal string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// Test. Null becomes empty. Default empty.
        /// </summary>
        internal string Template
        {
            get { return _Template; }
            set { _Template = value ?? ""; }
        }

        /// <summary>
        /// Score, 0 to 1. Default 0.
        /// </summary>
        internal double Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Time the model took, or null when it was not recorded. Default null.
        /// </summary>
        internal double? AnswerMs
        {
            get { return _AnswerMs; }
            set { _AnswerMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time until the first output, or null when the endpoint did not stream. Default null.
        /// </summary>
        internal double? FirstOutputMs
        {
            get { return _FirstOutputMs; }
            set { _FirstOutputMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens. Below zero counts as zero. Default 0.
        /// </summary>
        internal long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens. Below zero counts as zero. Default 0.
        /// </summary>
        internal long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Reasoning tokens, or null when they were not reported. Default null.
        /// </summary>
        internal long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests. Below zero counts as zero. Default 0.
        /// </summary>
        internal long Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries. Below zero counts as zero. Default 0.
        /// </summary>
        internal long Retries
        {
            get { return _Retries; }
            set { _Retries = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks. Below zero counts as zero. Default 0.
        /// </summary>
        internal long ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks that passed. Below zero counts as zero. Default 0.
        /// </summary>
        internal long ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost, or null when a request has no price. Default null.
        /// </summary>
        internal decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Require.Money(value); }
        }

        /// <summary>
        /// Whether the trial got the full score. The sum of weighted checks can miss 1 by a rounding error.
        /// </summary>
        internal bool Solved
        {
            get { return Graded && Score >= 1 - 1e-9; }
        }

        internal ProfileTrial(string runId, string caseId, string dimension)
        {
            RunId = Require.NotBlank(runId, nameof(runId));
            CaseId = Require.NotNull(caseId, nameof(caseId));
            Dimension = Require.NotNull(dimension, nameof(dimension));
        }
    }
}

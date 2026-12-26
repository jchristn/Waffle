namespace Waffle.Reporting
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Usage across a run.
    /// </summary>
    public class UsageSummary
    {
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _JudgeRequests = 0;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private decimal? _EstimatedCostUsd = null;

        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests sent to the judge.
        /// </summary>
        public long JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the judge, or null when no request to a judge was measured. They are no part of InputTokens.
        /// Default null. Negative values become 0.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the judge, or null when no request to a judge was measured. They are no part of OutputTokens.
        /// Default null. Negative values become 0.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is no part of
        /// EstimatedCostUsd. Default null. Negative values become 0.
        /// </summary>
        public decimal? JudgeCostUsd
        {
            get { return _JudgeCostUsd; }
            set { _JudgeCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether some token counts of the judge were estimated, because it does not report usage. Default false.
        /// </summary>
        public bool JudgeTokensEstimated { get; set; } = false;

        /// <summary>
        /// Estimated cost when prices were given, otherwise null.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when some token counts were estimated because the subject does not report usage.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Input and output tokens of the tested model, without the judge. Not in the JSON, because it is a sum of other fields.
        /// </summary>
        [JsonIgnore]
        public long TokensWithoutJudge
        {
            get { return Guard.Add(InputTokens, OutputTokens); }
        }

        /// <summary>
        /// Input and output tokens of the tested model and the judge. Not in the JSON, because it is a sum of other fields.
        /// </summary>
        [JsonIgnore]
        public long TokensWithJudge
        {
            get { return JudgeTotals.Tokens(TokensWithoutJudge, JudgeInputTokens, JudgeOutputTokens); }
        }

        /// <summary>
        /// Requests to the tested model and the judge. Not in the JSON, because it is a sum of other fields.
        /// </summary>
        [JsonIgnore]
        public long RequestsWithJudge
        {
            get { return Guard.Add(Requests, JudgeRequests); }
        }

        /// <summary>
        /// Cost of the tested model and the judge, or null when either is not known. EstimatedCostUsd is the cost without the
        /// judge. Not in the JSON, because it is a sum of other fields.
        /// </summary>
        [JsonIgnore]
        public decimal? CostUsdWithJudge
        {
            get { return JudgeTotals.Cost(EstimatedCostUsd, JudgeRequests, JudgeCostUsd); }
        }
    }
}

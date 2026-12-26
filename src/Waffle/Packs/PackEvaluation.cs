namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Reporting;

    /// <summary>
    /// The pack section of a report. It never enters the behavior score.
    /// </summary>
    public class PackEvaluation
    {
        private List<string> _Warnings = new List<string>();
        private int _PlannedTrials = 0;
        private int _Requests = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _CostUsd = null;
        private long _JudgeRequests = 0;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private List<PackResult> _Packs = new List<PackResult>();

        /// <summary>
        /// False when a limit stopped the step before every trial ran.
        /// </summary>
        public bool Complete { get; set; } = true;

        /// <summary>
        /// Why it stopped early, or null.
        /// </summary>
        public string? StopReason { get; set; }

        /// <summary>
        /// Things worth knowing about the run. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Warnings
        {
            get { return _Warnings; }
            set { _Warnings = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Trials that were asked for. Negative values become 0.
        /// </summary>
        public int PlannedTrials
        {
            get { return _PlannedTrials; }
            set { _PlannedTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Times a subject was started, retries included. Negative values become 0.
        /// </summary>
        public int Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens in total. Negative values become 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens in total. Negative values become 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated cost, or null without prices. Negative values become 0.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests to the judge, retries included. Default 0. Negative values become 0.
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
        /// CostUsd. Default null. Negative values become 0.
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
        /// Whether some token counts of the subject were estimated, because it does not report usage. Default false.
        /// </summary>
        public bool TokensEstimated { get; set; } = false;

        /// <summary>
        /// Results by pack, in the order given. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackResult> Packs
        {
            get { return _Packs; }
            set { _Packs = Guard.NoNulls(value); }
        }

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
        /// Cost of the tested model and the judge, or null when either is not known. CostUsd is the cost without the
        /// judge. Not in the JSON, because it is a sum of other fields.
        /// </summary>
        [JsonIgnore]
        public decimal? CostUsdWithJudge
        {
            get { return JudgeTotals.Cost(CostUsd, JudgeRequests, JudgeCostUsd); }
        }
    }
}

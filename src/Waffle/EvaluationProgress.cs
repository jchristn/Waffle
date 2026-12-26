namespace Waffle
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A progress snapshot. Each report is a new object; safe to keep.
    /// </summary>
    public class EvaluationProgress
    {
        private int _TotalTrials = 0;
        private int _CompletedTrials = 0;
        private int _ActiveTrials = 0;
        private int _Errors = 0;
        private long _Requests = 0;
        private long _Retries = 0;
        private long _ChecksTotal = 0;
        private long _ChecksPassed = 0;
        private long _JudgeRequests = 0;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _EstimatedCostUsd = null;
        private List<DimensionProgress> _Dimensions = new List<DimensionProgress>();
        private EvaluationPhaseEnum _Phase = EvaluationPhaseEnum.Planning;

        /// <summary>
        /// Phase.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public EvaluationPhaseEnum Phase
        {
            get { return _Phase; }
            set { _Phase = Guard.Defined(value); }
        }

        /// <summary>
        /// Trials planned.
        /// </summary>
        public int TotalTrials
        {
            get { return _TotalTrials; }
            set { _TotalTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials finished.
        /// </summary>
        public int CompletedTrials
        {
            get { return _CompletedTrials; }
            set { _CompletedTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials under way. Default 0, clamped to 0 or more.
        /// </summary>
        public int ActiveTrials
        {
            get { return _ActiveTrials; }
            set { _ActiveTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests sent to the subject so far, retries and those before a resume included. Default 0, clamped to 0 or more.
        /// </summary>
        public long Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests that were sent again so far, those before a resume included. Default 0, clamped to 0 or more.
        /// </summary>
        public long Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Errored trials so far.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks of the finished trials. Default 0, clamped to 0 or more.
        /// </summary>
        public long ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks of the finished trials that passed. Default 0, clamped to 0 or more.
        /// </summary>
        public long ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests to judges so far, those before a resume included. Default 0, clamped to 0 or more.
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
        /// Input tokens so far.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens so far.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost so far, when prices were given.
        /// </summary>
        public decimal? EstimatedCostUsd
        {
            get { return _EstimatedCostUsd; }
            set { _EstimatedCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Latest event in plain language, for example a failed check.
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// Per-dimension progress.
        /// </summary>
        public List<DimensionProgress> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = value ?? new List<DimensionProgress>(); }
        }
    }
}

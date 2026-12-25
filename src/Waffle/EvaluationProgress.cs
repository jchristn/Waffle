namespace Waffle
{
    using System.Collections.Generic;

    /// <summary>
    /// A progress snapshot. Each report is a new object; safe to keep.
    /// </summary>
    public class EvaluationProgress
    {
        private int _TotalTrials = 0;
        private int _CompletedTrials = 0;
        private int _Errors = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private decimal? _EstimatedCostUsd = null;
        private List<DimensionProgress> _Dimensions = new List<DimensionProgress>();

        /// <summary>
        /// Phase.
        /// </summary>
        public EvaluationPhaseEnum Phase { get; set; } = EvaluationPhaseEnum.Planning;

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
        /// Errored trials so far.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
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

namespace Waffle
{
    using System.Collections.Generic;

    /// <summary>
    /// A progress snapshot. Each report is a new object; safe to keep.
    /// </summary>
    public class EvaluationProgress
    {
        /// <summary>
        /// Phase.
        /// </summary>
        public EvaluationPhaseEnum Phase { get; set; } = EvaluationPhaseEnum.Planning;

        /// <summary>
        /// Trials planned.
        /// </summary>
        public int TotalTrials { get; set; } = 0;

        /// <summary>
        /// Trials finished.
        /// </summary>
        public int CompletedTrials { get; set; } = 0;

        /// <summary>
        /// Errored trials so far.
        /// </summary>
        public int Errors { get; set; } = 0;

        /// <summary>
        /// Input tokens so far.
        /// </summary>
        public long InputTokens { get; set; } = 0;

        /// <summary>
        /// Output tokens so far.
        /// </summary>
        public long OutputTokens { get; set; } = 0;

        /// <summary>
        /// Cost so far, when prices were given.
        /// </summary>
        public decimal? EstimatedCostUsd { get; set; }

        /// <summary>
        /// Latest event in plain language, for example a failed check.
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// Per-dimension progress.
        /// </summary>
        public List<DimensionProgress> Dimensions { get; set; } = new List<DimensionProgress>();
    }
}

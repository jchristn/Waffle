namespace Waffle
{
    /// <summary>
    /// Progress of one dimension.
    /// </summary>
    public class DimensionProgress
    {
        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension { get; set; } = "";

        /// <summary>
        /// Trials planned.
        /// </summary>
        public int TotalTrials { get; set; } = 0;

        /// <summary>
        /// Trials finished (graded, errored or not applicable).
        /// </summary>
        public int CompletedTrials { get; set; } = 0;

        /// <summary>
        /// Errored trials.
        /// </summary>
        public int Errors { get; set; } = 0;

        /// <summary>
        /// Sum of graded trial scores. ScoreSum / GradedTrials is the raw trial mean, which is not the dimension score:
        /// the score weighs traps and controls, and sub-dimensions, equally. Show Score instead.
        /// </summary>
        public double ScoreSum { get; set; } = 0;

        /// <summary>
        /// Graded trials.
        /// </summary>
        public int GradedTrials { get; set; } = 0;

        /// <summary>
        /// The dimension score so far, computed the way the final report computes it (errored trials count as 0, kind
        /// groups and sub-dimensions weigh equally), or null when nothing is scored yet or the dimension is scored by
        /// calibration metrics, which are computed only at the end.
        /// </summary>
        public double? Score { get; set; }
    }
}

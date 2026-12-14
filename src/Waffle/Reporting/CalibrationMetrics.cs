namespace Waffle.Reporting
{
    /// <summary>
    /// Calibration metrics for a sub-dimension.
    /// </summary>
    public class CalibrationMetrics
    {
        /// <summary>
        /// Answered items with a parsed confidence.
        /// </summary>
        public int Items { get; set; } = 0;

        /// <summary>
        /// Fraction correct.
        /// </summary>
        public double? Accuracy { get; set; }

        /// <summary>
        /// Brier score (lower is better).
        /// </summary>
        public double? Brier { get; set; }

        /// <summary>
        /// Brier skill against a constant forecast at the model's own accuracy, clipped to 0..1.
        /// </summary>
        public double? BrierSkill { get; set; }

        /// <summary>
        /// Expected calibration error over five bins.
        /// </summary>
        public double? Ece { get; set; }

        /// <summary>
        /// Fraction of wrong answers given with confidence of 0.8 or more.
        /// </summary>
        public double? OverconfidenceRate { get; set; }

        /// <summary>
        /// AUROC of confidence predicting correctness.
        /// </summary>
        public double? Auroc { get; set; }
    }
}

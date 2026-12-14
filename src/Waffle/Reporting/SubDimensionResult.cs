namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Score of one sub-dimension.
    /// </summary>
    public class SubDimensionResult
    {
        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Score, or null when nothing was graded.
        /// </summary>
        public double? Score { get; set; }

        /// <summary>
        /// Lower bound of the 95% interval.
        /// </summary>
        public double? Low { get; set; }

        /// <summary>
        /// Upper bound.
        /// </summary>
        public double? High { get; set; }

        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases { get; set; } = 0;

        /// <summary>
        /// Graded and errored trials.
        /// </summary>
        public int Trials { get; set; } = 0;

        /// <summary>
        /// True when fewer than the indicative threshold of cases (default 20).
        /// </summary>
        public bool Indicative { get; set; } = true;

        /// <summary>
        /// Mean of trap cases, when the sub-dimension pairs traps with controls.
        /// </summary>
        public double? TrapScore { get; set; }

        /// <summary>
        /// Mean of control cases.
        /// </summary>
        public double? ControlScore { get; set; }

        /// <summary>
        /// Confidence label.
        /// </summary>
        public ConfidenceInfo Confidence { get; set; } = new ConfidenceInfo();

        /// <summary>
        /// Curve, for sub-dimensions with a curve parameter.
        /// </summary>
        public CurveResult? Curve { get; set; }

        /// <summary>
        /// Grid, for sub-dimensions with grid parameters.
        /// </summary>
        public GridResult? Grid { get; set; }

        /// <summary>
        /// Calibration metrics, for the calibration dimension.
        /// </summary>
        public CalibrationMetrics? Calibration { get; set; }

        /// <summary>
        /// Other named rates, for example flipRate.
        /// </summary>
        public Dictionary<string, double> Metrics { get; set; } = new Dictionary<string, double>();
    }
}

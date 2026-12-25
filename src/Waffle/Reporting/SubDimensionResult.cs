namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Score of one sub-dimension.
    /// </summary>
    public class SubDimensionResult
    {
        private string _Id = "";
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private int _Trials = 0;
        private double? _TrapScore = null;
        private double? _ControlScore = null;
        private ConfidenceInfo _Confidence = new ConfidenceInfo();
        private Dictionary<string, double> _Metrics = new Dictionary<string, double>();

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Score, or null when nothing was graded.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Lower bound of the 95% interval.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Guard.Fraction(value); }
        }

        /// <summary>
        /// Upper bound.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Guard.Fraction(value); }
        }

        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Graded and errored trials.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when fewer than the indicative threshold of cases (default 20).
        /// </summary>
        public bool Indicative { get; set; } = true;

        /// <summary>
        /// Mean of trap cases, when the sub-dimension pairs traps with controls.
        /// </summary>
        public double? TrapScore
        {
            get { return _TrapScore; }
            set { _TrapScore = Guard.Fraction(value); }
        }

        /// <summary>
        /// Mean of control cases.
        /// </summary>
        public double? ControlScore
        {
            get { return _ControlScore; }
            set { _ControlScore = Guard.Fraction(value); }
        }

        /// <summary>
        /// Confidence label.
        /// </summary>
        public ConfidenceInfo Confidence
        {
            get { return _Confidence; }
            set { _Confidence = value ?? new ConfidenceInfo(); }
        }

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
        public Dictionary<string, double> Metrics
        {
            get { return _Metrics; }
            set { _Metrics = value ?? new Dictionary<string, double>(); }
        }
    }
}

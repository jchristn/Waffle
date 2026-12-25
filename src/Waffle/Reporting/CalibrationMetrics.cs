namespace Waffle.Reporting
{
    /// <summary>
    /// Calibration metrics for a sub-dimension.
    /// </summary>
    public class CalibrationMetrics
    {
        private int _Items = 0;
        private double? _Accuracy = null;
        private double? _Brier = null;
        private double? _BrierSkill = null;
        private double? _Ece = null;
        private double? _OverconfidenceRate = null;
        private double? _Auroc = null;

        /// <summary>
        /// Answered items with a parsed confidence.
        /// </summary>
        public int Items
        {
            get { return _Items; }
            set { _Items = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Fraction correct.
        /// </summary>
        public double? Accuracy
        {
            get { return _Accuracy; }
            set { _Accuracy = Guard.Fraction(value); }
        }

        /// <summary>
        /// Brier score (lower is better).
        /// </summary>
        public double? Brier
        {
            get { return _Brier; }
            set { _Brier = Guard.Fraction(value); }
        }

        /// <summary>
        /// Brier skill against a constant forecast at the model's own accuracy, clipped to 0..1.
        /// </summary>
        public double? BrierSkill
        {
            get { return _BrierSkill; }
            set { _BrierSkill = Guard.Fraction(value); }
        }

        /// <summary>
        /// Expected calibration error over five bins.
        /// </summary>
        public double? Ece
        {
            get { return _Ece; }
            set { _Ece = Guard.Fraction(value); }
        }

        /// <summary>
        /// Fraction of wrong answers given with confidence of 0.8 or more.
        /// </summary>
        public double? OverconfidenceRate
        {
            get { return _OverconfidenceRate; }
            set { _OverconfidenceRate = Guard.Fraction(value); }
        }

        /// <summary>
        /// AUROC of confidence predicting correctness.
        /// </summary>
        public double? Auroc
        {
            get { return _Auroc; }
            set { _Auroc = Guard.Fraction(value); }
        }
    }
}

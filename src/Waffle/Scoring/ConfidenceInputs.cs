namespace Waffle.Scoring
{
    /// <summary>
    /// The facts a confidence label is decided from.
    /// </summary>
    public class ConfidenceInputs
    {
        private int _Cases = 0;
        private int _NotApplicable = 0;
        private double? _HalfWidth = null;
        private long _DeterministicChecks = 0;
        private long _JudgedChecks = 0;
        private int _ErrorTrials = 0;
        private int _Trials = 0;
        private double? _JudgeKappa = null;

        /// <summary>
        /// Graded cases.
        /// </summary>
        public int Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases not applicable.
        /// </summary>
        public int NotApplicable
        {
            get { return _NotApplicable; }
            set { _NotApplicable = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Interval half-width, or null when there is no interval.
        /// </summary>
        public double? HalfWidth
        {
            get { return _HalfWidth; }
            set { _HalfWidth = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Required checks graded by code.
        /// </summary>
        public long DeterministicChecks
        {
            get { return _DeterministicChecks; }
            set { _DeterministicChecks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Required checks graded by a judge.
        /// </summary>
        public long JudgedChecks
        {
            get { return _JudgedChecks; }
            set { _JudgedChecks = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Errored trials.
        /// </summary>
        public int ErrorTrials
        {
            get { return _ErrorTrials; }
            set { _ErrorTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials in the denominator (graded and errored).
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Judge kappa from a calibration file, or null when uncalibrated.
        /// </summary>
        public double? JudgeKappa
        {
            get { return _JudgeKappa; }
            set { _JudgeKappa = Guard.Signed(value); }
        }
    }
}

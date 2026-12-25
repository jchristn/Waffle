namespace Waffle.Scoring
{
    using System;

    /// <summary>
    /// Thresholds for confidence labels, strengths and weaknesses. All values are settings with documented defaults.
    /// </summary>
    public class ScoringSettings
    {
        private int _IndicativeCases = 20;
        private int _HighMinCases = 30;
        private double _HighMaxHalfWidth = 0.08;
        private double _HighMinDeterministicFraction = 0.9;
        private double _HighMaxErrorRate = 0.02;
        private int _MediumMinCases = 20;
        private double _MediumMaxHalfWidth = 0.15;
        private double _MinJudgeKappa = 0.6;
        private int _InsufficientMinCases = 5;
        private double _StrongThreshold = 0.9;
        private double _WeakThreshold = 0.6;
        private double _CapacityThreshold = 0.9;
        private int _BootstrapResamples = 2000;
        private double _MaxErrorRate = 0.05;

        /// <summary>
        /// A sub-dimension or dimension with fewer graded cases is marked indicative. Default 20.
        /// Minimum 0.
        /// </summary>
        public int IndicativeCases
        {
            get { return _IndicativeCases; }
            set { _IndicativeCases = Guard.Setting(value, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// High needs at least this many cases. Default 30.
        /// Minimum 0.
        /// </summary>
        public int HighMinCases
        {
            get { return _HighMinCases; }
            set { _HighMinCases = Guard.Setting(value, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// High needs an interval half-width at most this. Default 0.08.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double HighMaxHalfWidth
        {
            get { return _HighMaxHalfWidth; }
            set { _HighMaxHalfWidth = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// High needs at least this fraction of checks graded by code. Default 0.9.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double HighMinDeterministicFraction
        {
            get { return _HighMinDeterministicFraction; }
            set { _HighMinDeterministicFraction = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// High needs an error rate under this. Default 0.02.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double HighMaxErrorRate
        {
            get { return _HighMaxErrorRate; }
            set { _HighMaxErrorRate = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Medium needs at least this many cases. Default 20.
        /// Minimum 0.
        /// </summary>
        public int MediumMinCases
        {
            get { return _MediumMinCases; }
            set { _MediumMinCases = Guard.Setting(value, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// Medium needs an interval half-width at most this. Default 0.15.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double MediumMaxHalfWidth
        {
            get { return _MediumMaxHalfWidth; }
            set { _MediumMaxHalfWidth = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Judged checks count toward Medium only from a judge with at least this kappa. Default 0.6.
        /// Minimum -1, maximum 1.
        /// </summary>
        public double MinJudgeKappa
        {
            get { return _MinJudgeKappa; }
            set { _MinJudgeKappa = Guard.Setting(value, -1, 1); }
        }

        /// <summary>
        /// Fewer graded cases than this is Insufficient. Default 5.
        /// Minimum 0.
        /// </summary>
        public int InsufficientMinCases
        {
            get { return _InsufficientMinCases; }
            set { _InsufficientMinCases = Guard.Setting(value, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// Score at or above which a Medium or High result is a strength. Default 0.9.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double StrongThreshold
        {
            get { return _StrongThreshold; }
            set { _StrongThreshold = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Score at or below which a Medium or High result is a weakness. Default 0.6.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double WeakThreshold
        {
            get { return _WeakThreshold; }
            set { _WeakThreshold = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Compliance below which a curve has its knee. Default 0.9.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double CapacityThreshold
        {
            get { return _CapacityThreshold; }
            set { _CapacityThreshold = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Percentile bootstrap resamples. Default 2000, minimum 100.
        /// Minimum 100.
        /// </summary>
        public int BootstrapResamples
        {
            get { return _BootstrapResamples; }
            set { _BootstrapResamples = Guard.Setting(value, 100, Int32.MaxValue); }
        }

        /// <summary>
        /// Error rate above which a score is Insufficient (the run's incomplete threshold). Default 0.05.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double MaxErrorRate
        {
            get { return _MaxErrorRate; }
            set { _MaxErrorRate = Guard.Setting(value, 0, 1); }
        }
    }
}

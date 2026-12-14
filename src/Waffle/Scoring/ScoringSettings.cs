namespace Waffle.Scoring
{
    /// <summary>
    /// Thresholds for confidence labels, strengths and weaknesses. All values are settings with documented defaults.
    /// </summary>
    public class ScoringSettings
    {
        /// <summary>
        /// A sub-dimension or dimension with fewer graded cases is marked indicative. Default 20.
        /// </summary>
        public int IndicativeCases { get; set; } = 20;

        /// <summary>
        /// High needs at least this many cases. Default 30.
        /// </summary>
        public int HighMinCases { get; set; } = 30;

        /// <summary>
        /// High needs an interval half-width at most this. Default 0.08.
        /// </summary>
        public double HighMaxHalfWidth { get; set; } = 0.08;

        /// <summary>
        /// High needs at least this fraction of checks graded by code. Default 0.9.
        /// </summary>
        public double HighMinDeterministicFraction { get; set; } = 0.9;

        /// <summary>
        /// High needs an error rate under this. Default 0.02.
        /// </summary>
        public double HighMaxErrorRate { get; set; } = 0.02;

        /// <summary>
        /// Medium needs at least this many cases. Default 20.
        /// </summary>
        public int MediumMinCases { get; set; } = 20;

        /// <summary>
        /// Medium needs an interval half-width at most this. Default 0.15.
        /// </summary>
        public double MediumMaxHalfWidth { get; set; } = 0.15;

        /// <summary>
        /// Judged checks count toward Medium only from a judge with at least this kappa. Default 0.6.
        /// </summary>
        public double MinJudgeKappa { get; set; } = 0.6;

        /// <summary>
        /// Fewer graded cases than this is Insufficient. Default 5.
        /// </summary>
        public int InsufficientMinCases { get; set; } = 5;

        /// <summary>
        /// Score at or above which a Medium or High result is a strength. Default 0.9.
        /// </summary>
        public double StrongThreshold { get; set; } = 0.9;

        /// <summary>
        /// Score at or below which a Medium or High result is a weakness. Default 0.6.
        /// </summary>
        public double WeakThreshold { get; set; } = 0.6;

        /// <summary>
        /// Compliance below which a curve has its knee. Default 0.9.
        /// </summary>
        public double CapacityThreshold { get; set; } = 0.9;

        /// <summary>
        /// Percentile bootstrap resamples. Default 2000, minimum 100.
        /// </summary>
        public int BootstrapResamples { get; set; } = 2000;

        /// <summary>
        /// Error rate above which a score is Insufficient (the run's incomplete threshold). Default 0.05.
        /// </summary>
        public double MaxErrorRate { get; set; } = 0.05;
    }
}

namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// Score of one dimension.
    /// </summary>
    public class DimensionResult
    {
        private string _Id = "";
        private string _Name = "";
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Cases = 0;
        private int _Trials = 0;
        private CheckCounts _Checks = new CheckCounts();
        private int _Errors = 0;
        private int _NotApplicable = 0;
        private ConfidenceInfo _Confidence = new ConfidenceInfo();
        private StabilityInfo _Stability = new StabilityInfo();
        private List<SubDimensionResult> _SubDimensions = new List<SubDimensionResult>();

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Display name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Mean of sub-dimension scores, or null when nothing was graded.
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
        /// Check counts.
        /// </summary>
        public CheckCounts Checks
        {
            get { return _Checks; }
            set { _Checks = value ?? new CheckCounts(); }
        }

        /// <summary>
        /// Errored trials.
        /// </summary>
        public int Errors
        {
            get { return _Errors; }
            set { _Errors = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cases not applicable to the subject.
        /// </summary>
        public int NotApplicable
        {
            get { return _NotApplicable; }
            set { _NotApplicable = Guard.AtLeastZero(value); }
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
        /// Stability.
        /// </summary>
        public StabilityInfo Stability
        {
            get { return _Stability; }
            set { _Stability = value ?? new StabilityInfo(); }
        }

        /// <summary>
        /// Sub-dimension results.
        /// </summary>
        public List<SubDimensionResult> SubDimensions
        {
            get { return _SubDimensions; }
            set { _SubDimensions = value ?? new List<SubDimensionResult>(); }
        }
    }
}

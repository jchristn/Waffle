namespace Waffle.Reporting
{
    /// <summary>
    /// The unweighted mean across evaluated dimensions.
    /// </summary>
    public class OverallResult
    {
        private double? _Score = null;
        private double? _Low = null;
        private double? _High = null;
        private int _Dimensions = 0;

        /// <summary>
        /// Overall score, or null when nothing was graded.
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
        /// Upper bound of the 95% interval.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Guard.Fraction(value); }
        }

        /// <summary>
        /// Dimensions with a score.
        /// </summary>
        public int Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = Guard.AtLeastZero(value); }
        }
    }
}

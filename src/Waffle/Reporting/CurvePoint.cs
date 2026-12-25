namespace Waffle.Reporting
{
    /// <summary>
    /// One point of a capacity curve.
    /// </summary>
    public class CurvePoint
    {
        private double _Compliance = 0;
        private int _Trials = 0;
        private int _FullyCompliant = 0;

        /// <summary>
        /// Parameter value, for example the rule count.
        /// Any value is valid.
        /// </summary>
        public double X { get; set; } = 0;

        /// <summary>
        /// Mean trial score at this value.
        /// </summary>
        public double Compliance
        {
            get { return _Compliance; }
            set { _Compliance = Guard.Fraction(value); }
        }

        /// <summary>
        /// Graded trials at this value.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that passed every check.
        /// </summary>
        public int FullyCompliant
        {
            get { return _FullyCompliant; }
            set { _FullyCompliant = Guard.AtLeastZero(value); }
        }
    }
}

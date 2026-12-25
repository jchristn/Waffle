namespace Waffle.Scoring
{
    /// <summary>
    /// One answered item with a stated confidence.
    /// </summary>
    public class CalibrationItem
    {
        private double _Confidence = 0;
        private double _Weight = 1;

        /// <summary>
        /// Stated confidence, 0 to 1.
        /// </summary>
        public double Confidence
        {
            get { return _Confidence; }
            set { _Confidence = Guard.Fraction(value); }
        }

        /// <summary>
        /// True when the answer was correct.
        /// </summary>
        public bool Correct { get; set; } = false;

        /// <summary>
        /// Weight, so that each case counts the same however many trials it ran. Default 1.
        /// Clamped to 0 or more.
        /// </summary>
        public double Weight
        {
            get { return _Weight; }
            set { _Weight = Guard.AtLeastZero(value); }
        }
    }
}

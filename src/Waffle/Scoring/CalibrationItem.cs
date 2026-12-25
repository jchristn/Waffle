namespace Waffle.Scoring
{
    /// <summary>
    /// One answered item with a stated confidence.
    /// </summary>
    public class CalibrationItem
    {
        private double _Confidence = 0;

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
    }
}

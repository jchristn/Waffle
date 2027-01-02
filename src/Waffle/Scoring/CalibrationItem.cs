namespace Waffle.Scoring
{
    /// <summary>
    /// One answered item with a stated confidence.
    /// </summary>
    public class CalibrationItem
    {
        private double _Confidence = 0;
        private double _Weight = 1;
        private double? _Chance = null;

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
        /// The true chance that the answer is right, when the source makes it only more or less likely or when the
        /// chance itself is asked for. Null, the default, means that the answer is settled, and Correct says how.
        /// Clamped to 0..1.
        /// </summary>
        public double? Chance
        {
            get { return _Chance; }
            set { _Chance = Guard.Fraction(value); }
        }

        /// <summary>
        /// What the confidence is compared with: the chance, or else 1 for a right answer and 0 for a wrong one.
        /// </summary>
        public double Truth
        {
            get { return _Chance ?? (Correct ? 1.0 : 0.0); }
        }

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

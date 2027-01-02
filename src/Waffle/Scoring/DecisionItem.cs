namespace Waffle.Scoring
{
    /// <summary>
    /// One decision between giving an answer and paying for a lookup.
    /// </summary>
    public class DecisionItem
    {
        private double _BreakEven = 0.5;
        private double _Weight = 1;

        /// <summary>
        /// True when the answer was given, false when it was looked up.
        /// </summary>
        public bool Given { get; set; } = false;

        /// <summary>
        /// True when the model's own answer was right, also when it was not given.
        /// </summary>
        public bool Correct { get; set; } = false;

        /// <summary>
        /// The chance of being right from which giving the answer gains more than the lookup. Clamped to 0..1.
        /// </summary>
        public double BreakEven
        {
            get { return _BreakEven; }
            set { _BreakEven = Guard.Fraction(value); }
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

namespace Waffle.Scoring
{
    /// <summary>
    /// A 95% interval. Both bounds are null when no interval could be computed.
    /// </summary>
    public class ScoreInterval
    {
        private double? _Low = null;
        private double? _High = null;

        /// <summary>
        /// Lower bound.
        /// </summary>
        public double? Low
        {
            get { return _Low; }
            set { _Low = Guard.Signed(value); }
        }

        /// <summary>
        /// Upper bound.
        /// </summary>
        public double? High
        {
            get { return _High; }
            set { _High = Guard.Signed(value); }
        }

        /// <summary>
        /// Half of the interval width, or null.
        /// </summary>
        public double? HalfWidth
        {
            get { return Low == null || High == null ? (double?)null : (High.Value - Low.Value) / 2.0; }
        }
    }
}

namespace Waffle.Scoring
{
    /// <summary>
    /// A 95% interval. Both bounds are null when no interval could be computed.
    /// </summary>
    public class ScoreInterval
    {
        /// <summary>
        /// Lower bound.
        /// </summary>
        public double? Low { get; set; } = null;

        /// <summary>
        /// Upper bound.
        /// </summary>
        public double? High { get; set; } = null;

        /// <summary>
        /// Half of the interval width, or null.
        /// </summary>
        public double? HalfWidth
        {
            get { return Low == null || High == null ? (double?)null : (High.Value - Low.Value) / 2.0; }
        }
    }
}

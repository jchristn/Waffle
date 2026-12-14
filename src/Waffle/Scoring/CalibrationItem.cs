namespace Waffle.Scoring
{
    /// <summary>
    /// One answered item with a stated confidence.
    /// </summary>
    public class CalibrationItem
    {
        /// <summary>
        /// Stated confidence, 0 to 1.
        /// </summary>
        public double Confidence { get; set; } = 0;

        /// <summary>
        /// True when the answer was correct.
        /// </summary>
        public bool Correct { get; set; } = false;
    }
}

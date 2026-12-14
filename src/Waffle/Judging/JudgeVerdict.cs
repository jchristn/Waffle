namespace Waffle.Judging
{
    /// <summary>
    /// A judge's verdict on one criterion.
    /// </summary>
    public class JudgeVerdict
    {
        /// <summary>
        /// True when the response meets the criterion.
        /// </summary>
        public bool Passed { get; set; } = false;

        /// <summary>
        /// Evidence quoted by the judge. Never null.
        /// </summary>
        public string Evidence { get; set; } = "";

        /// <summary>
        /// Raw judge output, truncated, for inspection.
        /// </summary>
        public string Raw { get; set; } = "";
    }
}

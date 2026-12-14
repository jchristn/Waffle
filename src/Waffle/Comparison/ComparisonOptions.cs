namespace Waffle.Comparison
{
    /// <summary>
    /// Settings for a paired comparison.
    /// </summary>
    public class ComparisonOptions
    {
        /// <summary>
        /// Drops smaller than this are never a regression. Default 0.02, range 0 to 1.
        /// </summary>
        public double Tolerance { get; set; } = 0.02;

        /// <summary>
        /// A change is called significant only with at least this many matched cases. Default 5, minimum 1.
        /// </summary>
        public int MinMatchedCases { get; set; } = 5;

        /// <summary>
        /// Significance level for the paired sign test over cases whose scores differ. Default 0.05.
        /// </summary>
        public double Alpha { get; set; } = 0.05;

        /// <summary>
        /// Paired bootstrap resamples. Default 2000.
        /// </summary>
        public int BootstrapResamples { get; set; } = 2000;

        /// <summary>
        /// Bootstrap seed. Default 1234.
        /// </summary>
        public int Seed { get; set; } = 1234;

        /// <summary>
        /// Compare the matched cases when the case sets differ, instead of failing.
        /// </summary>
        public bool AllowPartial { get; set; } = false;
    }
}

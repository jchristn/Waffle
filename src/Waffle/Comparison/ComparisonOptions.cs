namespace Waffle.Comparison
{
    using System;

    /// <summary>
    /// Settings for a paired comparison.
    /// </summary>
    public class ComparisonOptions
    {
        /// <summary>
        /// Default of <see cref="Tolerance"/>. The command line, the server and the MCP tools use it too, so that the same two
        /// reports get the same verdict everywhere.
        /// </summary>
        public const double DefaultTolerance = 0.02;

        private double _Tolerance = DefaultTolerance;
        private int _MinMatchedCases = 5;
        private double _Alpha = 0.05;
        private int _BootstrapResamples = 2000;

        /// <summary>
        /// Drops smaller than this are never a regression. Default 0.02, range 0 to 1.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double Tolerance
        {
            get { return _Tolerance; }
            set { _Tolerance = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// A change is called significant only with at least this many matched cases. Default 5, minimum 1.
        /// Minimum 1.
        /// </summary>
        public int MinMatchedCases
        {
            get { return _MinMatchedCases; }
            set { _MinMatchedCases = Guard.Setting(value, 1, Int32.MaxValue); }
        }

        /// <summary>
        /// Significance level for the paired sign test over cases whose scores differ. Default 0.05.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double Alpha
        {
            get { return _Alpha; }
            set { _Alpha = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Paired bootstrap resamples. Default 2000.
        /// Minimum 1.
        /// </summary>
        public int BootstrapResamples
        {
            get { return _BootstrapResamples; }
            set { _BootstrapResamples = Guard.Setting(value, 1, Int32.MaxValue); }
        }

        /// <summary>
        /// Bootstrap seed. Default 1234.
        /// Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 1234;

        /// <summary>
        /// Compare the matched cases when the case sets differ, instead of failing.
        /// </summary>
        public bool AllowPartial { get; set; } = false;
    }
}

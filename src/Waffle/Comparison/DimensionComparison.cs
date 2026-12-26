namespace Waffle.Comparison
{
    /// <summary>
    /// Paired comparison of one dimension or sub-dimension.
    /// </summary>
    public class DimensionComparison
    {
        private string _Id = "";
        private double? _Baseline = null;
        private double? _Candidate = null;
        private double? _Delta = null;
        private double? _Low = null;
        private double? _High = null;
        private int _MatchedCases = 0;
        private int _Discordant = 0;
        private double? _SignTestP = null;

        /// <summary>
        /// Dimension or sub-dimension id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Baseline score over matched cases.
        /// </summary>
        public double? Baseline
        {
            get { return _Baseline; }
            set { _Baseline = Guard.Fraction(value); }
        }

        /// <summary>
        /// Candidate score over matched cases.
        /// </summary>
        public double? Candidate
        {
            get { return _Candidate; }
            set { _Candidate = Guard.Fraction(value); }
        }

        /// <summary>
        /// Candidate minus baseline.
        /// </summary>
        public double? Delta
        {
            get { return _Delta; }
            set { _Delta = Guard.Signed(value); }
        }

        /// <summary>
        /// Lower bound of the 95% interval of the delta.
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
        /// Cases present in both reports.
        /// </summary>
        public int MatchedCases
        {
            get { return _MatchedCases; }
            set { _MatchedCases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Matched cases whose scores differ between the reports.
        /// </summary>
        public int Discordant
        {
            get { return _Discordant; }
            set { _Discordant = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Two-sided exact sign test p-value over the discordant cases, or null when none differ.
        /// </summary>
        public double? SignTestP
        {
            get { return _SignTestP; }
            set { _SignTestP = Guard.Fraction(value); }
        }

        /// <summary>
        /// True when the interval excludes zero, enough cases matched, and the sign test gives a value below the limit.
        /// </summary>
        public bool Significant { get; set; } = false;

        /// <summary>
        /// True when the drop exceeds the tolerance and is significant.
        /// </summary>
        public bool Regression { get; set; } = false;

        /// <summary>
        /// True when the gain exceeds the tolerance and is significant.
        /// </summary>
        public bool Improvement { get; set; } = false;

        /// <summary>
        /// Whether so few cases matched that no change could be significant, not even when every case changed. Any value is valid.
        /// Default false.
        /// </summary>
        public bool TooFewCases { get; set; } = false;

        /// <summary>
        /// Whether the score moved by more than the tolerance without being significant, so that neither a change nor its absence is
        /// shown. Any value is valid. Default false.
        /// </summary>
        public bool Uncertain { get; set; } = false;
    }
}

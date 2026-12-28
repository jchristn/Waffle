namespace Waffle.Reporting
{
    using Waffle.Performance;

    /// <summary>
    /// Run settings recorded in a report.
    /// </summary>
    public class SettingsInfo
    {
        private int _Variants = 3;
        private int? _MinCasesPerDimension = null;
        private int? _MinCasesPerSubDimension = null;
        private int _Trials = 3;
        private int _BootstrapResamples = 2000;
        private double _MaxErrorRate = 0.05;
        private int _MaxContextTokens = 32768;
        private int _MaxToolIterations = 12;
        private int _Concurrency = 4;
        private double _CapacityThreshold = 0.9;
        private string _Transcripts = "failed";

        /// <summary>
        /// Fixed variants per template, or 0 when cases were generated up to case targets.
        /// </summary>
        public int Variants
        {
            get { return _Variants; }
            set { _Variants = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Minimum distinct applicable cases per dimension the run aimed for, or null when Variants was fixed.
        /// </summary>
        public int? MinCasesPerDimension
        {
            get { return _MinCasesPerDimension; }
            set { _MinCasesPerDimension = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Minimum distinct applicable cases per sub-dimension the run aimed for, or null when Variants was fixed.
        /// </summary>
        public int? MinCasesPerSubDimension
        {
            get { return _MinCasesPerSubDimension; }
            set { _MinCasesPerSubDimension = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// How cases were generated, for example "at least 60 cases per dimension" or "variants 3".
        /// </summary>
        /// <returns>Text.</returns>
        public string DescribeCases()
        {
            if (MinCasesPerDimension == null) return "variants " + Variants.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string ret = "at least " + MinCasesPerDimension.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " cases per dimension";
            if (MinCasesPerSubDimension != null && MinCasesPerSubDimension.Value > 0)
                ret += " and " + MinCasesPerSubDimension.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + " per sub-dimension";
            return ret;
        }

        /// <summary>
        /// Trials per case.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Seed.
        /// Any value is valid.
        /// </summary>
        public int Seed { get; set; } = 0;

        /// <summary>
        /// Bootstrap resamples.
        /// </summary>
        public int BootstrapResamples
        {
            get { return _BootstrapResamples; }
            set { _BootstrapResamples = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Error rate above which the run is incomplete.
        /// </summary>
        public double MaxErrorRate
        {
            get { return _MaxErrorRate; }
            set { _MaxErrorRate = Guard.Fraction(value); }
        }

        /// <summary>
        /// Upper bound for long-context cases, in estimated tokens.
        /// </summary>
        public int MaxContextTokens
        {
            get { return _MaxContextTokens; }
            set { _MaxContextTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool loop limit per episode.
        /// </summary>
        public int MaxToolIterations
        {
            get { return _MaxToolIterations; }
            set { _MaxToolIterations = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials in flight.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Compliance threshold for the capacity knee.
        /// </summary>
        public double CapacityThreshold
        {
            get { return _CapacityThreshold; }
            set { _CapacityThreshold = Guard.Fraction(value); }
        }

        /// <summary>
        /// Transcript retention: none, failed or all.
        /// </summary>
        public string Transcripts
        {
            get { return _Transcripts; }
            set { _Transcripts = value ?? "failed"; }
        }

        /// <summary>
        /// Run label.
        /// </summary>
        public string? Label { get; set; }

        /// <summary>
        /// Streaming mode of the subject: off, auto or on. Null in reports from before 0.2.0, which never streamed.
        /// </summary>
        public string? Streaming { get; set; }

        /// <summary>
        /// The context window that decided which cases fit, or null when the subject did not say one.
        /// </summary>
        public ContextWindowFinding? ContextWindow { get; set; }
    }
}

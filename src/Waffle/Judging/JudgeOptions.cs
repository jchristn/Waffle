namespace Waffle.Judging
{
    using System;

    /// <summary>
    /// Settings for a judge backed by a subject.
    /// </summary>
    public class JudgeOptions
    {
        /// <summary>
        /// Default of <see cref="MaxRetries"/>, also of the judges that a server stores.
        /// </summary>
        public const int DefaultMaxRetries = 3;

        /// <summary>
        /// Default of <see cref="MaxTokens"/>, also of the judges that a server stores.
        /// </summary>
        public const int DefaultMaxTokens = 4096;

        private double? _Kappa = null;
        private int _MaxRetries = DefaultMaxRetries;
        private int _MaxTokens = DefaultMaxTokens;
        private PricingSettings _Pricing = new PricingSettings();

        /// <summary>
        /// Model family override; null detects it from the model name.
        /// </summary>
        public string? Family { get; set; }

        /// <summary>
        /// Family of the model under test, for the same-family warning; null detects it.
        /// </summary>
        public string? SubjectFamily { get; set; }

        /// <summary>
        /// Model under test, for family detection.
        /// </summary>
        public string? SubjectModel { get; set; }

        /// <summary>
        /// Kappa from a calibration file, recorded in the report.
        /// Minimum -1, maximum 1.
        /// </summary>
        public double? Kappa
        {
            get { return _Kappa; }
            set { _Kappa = Guard.Setting(value, -1, 1); }
        }

        /// <summary>
        /// Retries for transient errors and unparseable verdicts, 0 to 20. Default 3.
        /// Minimum 0, maximum 20.
        /// </summary>
        public int MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = Guard.Setting(value, 0, 20); }
        }

        /// <summary>
        /// Maximum judge output tokens. Default 4096, so reasoning models have room to write a verdict after thinking; an
        /// empty reply is retried with twice the budget (up to 32768).
        /// Minimum 1.
        /// </summary>
        public int MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Guard.Setting(value, 1, Int32.MaxValue); }
        }

        /// <summary>
        /// Prices of the judge, for the part of the cost that is its own. Without them that part is unknown. Default without
        /// prices. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public PricingSettings Pricing
        {
            get { return _Pricing; }
            set { _Pricing = Guard.NotNull(value); }
        }
    }
}

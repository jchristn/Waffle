namespace Waffle.Judging
{
    using System;

    /// <summary>
    /// Settings for a judge backed by a subject.
    /// </summary>
    public class JudgeOptions
    {
        private double? _Kappa = null;
        private int _MaxRetries = 3;
        private int _MaxTokens = 4096;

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
        /// Retries for transient errors and unparseable verdicts, 0 to 10. Default 3.
        /// Minimum 0, maximum 10.
        /// </summary>
        public int MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = Guard.Setting(value, 0, 10); }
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
    }
}

namespace Waffle.Judging
{
    /// <summary>
    /// Settings for a judge backed by a subject.
    /// </summary>
    public class JudgeOptions
    {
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
        /// </summary>
        public double? Kappa { get; set; }

        /// <summary>
        /// Retries for transient errors and unparseable verdicts, 0 to 10. Default 3.
        /// </summary>
        public int MaxRetries { get; set; } = 3;

        /// <summary>
        /// Maximum judge output tokens. Default 4096, so reasoning models have room to write a verdict after thinking; an
        /// empty reply is retried with twice the budget (up to 32768).
        /// </summary>
        public int MaxTokens { get; set; } = 4096;
    }
}

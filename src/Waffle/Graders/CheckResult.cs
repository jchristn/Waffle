namespace Waffle.Graders
{
    using Waffle.Cases;

    /// <summary>
    /// The outcome of one check within a trial.
    /// </summary>
    public class CheckResult
    {
        /// <summary>
        /// Check id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Passed, failed or not graded.
        /// </summary>
        public CheckStatusEnum Status { get; set; } = CheckStatusEnum.NotGraded;

        /// <summary>
        /// Short evidence for the outcome, for example the offending sentence. No secrets.
        /// </summary>
        public string? Evidence { get; set; }

        /// <summary>
        /// Grader type that produced the result.
        /// </summary>
        public string GradedBy { get; set; } = "";

        /// <summary>
        /// True when a judge model produced the result.
        /// </summary>
        public bool Judged { get; set; } = false;

        /// <summary>
        /// False for informational checks that do not count toward the score.
        /// </summary>
        public bool Required { get; set; } = true;

        /// <summary>
        /// Group label copied from the check spec.
        /// </summary>
        public string? Group { get; set; }

        /// <summary>
        /// calibration: the stated confidence, 0 to 1.
        /// </summary>
        public double? Confidence { get; set; }

        /// <summary>
        /// calibration: false when the model answered UNKNOWN.
        /// </summary>
        public bool? Answered { get; set; }
    }
}

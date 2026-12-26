namespace Waffle.Graders
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Cases;
    using Waffle.Judging;

    /// <summary>
    /// The outcome of one check within a trial.
    /// </summary>
    public class CheckResult
    {
        private string _Id = "";
        private string _GradedBy = "";
        private double? _Confidence = null;
        private double? _VoteAgreement = null;
        private CheckStatusEnum _Status = CheckStatusEnum.NotGraded;

        /// <summary>
        /// Check id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Passed, failed or not graded.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public CheckStatusEnum Status
        {
            get { return _Status; }
            set { _Status = Guard.Defined(value); }
        }

        /// <summary>
        /// Short evidence for the outcome, for example the offending sentence. No secrets.
        /// </summary>
        public string? Evidence { get; set; }

        /// <summary>
        /// Grader type that produced the result.
        /// </summary>
        public string GradedBy
        {
            get { return _GradedBy; }
            set { _GradedBy = value ?? ""; }
        }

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
        public double? Confidence
        {
            get { return _Confidence; }
            set { _Confidence = Guard.Fraction(value); }
        }

        /// <summary>
        /// calibration: false when the model answered UNKNOWN.
        /// </summary>
        public bool? Answered { get; set; }

        /// <summary>
        /// seededSet with a review: the counts and every match decision. Null, and left out of the JSON, for every other
        /// result.
        /// </summary>
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public ReviewOutcome? Review { get; set; }

        /// <summary>
        /// Every vote, when the check was judged with more than one. Null otherwise.
        /// </summary>
        public List<JudgeVote>? Votes { get; set; }

        /// <summary>
        /// Share of the verdicts on the larger side, 0.5 to 1. Null with a single vote or when no vote gave a verdict.
        /// Clamped to 0 to 1.
        /// </summary>
        public double? VoteAgreement
        {
            get { return _VoteAgreement; }
            set { _VoteAgreement = Guard.Fraction(value); }
        }
    }
}

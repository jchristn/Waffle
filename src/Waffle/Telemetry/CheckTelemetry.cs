namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Graders;

    /// <summary>
    /// One check of one trial.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class CheckTelemetry : TelemetryRecord
    {
        private CheckStatusEnum? _Outcome = null;
        private long? _ChecksInCall = null;
        private long? _Votes = null;
        private double? _Agreement = null;
        private double? _StatedConfidence = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Check; }
        }

        /// <summary>
        /// Check.
        /// </summary>
        public string? CheckId { get; set; }

        /// <summary>
        /// Grader.
        /// </summary>
        public string? Grader { get; set; }

        /// <summary>
        /// Group the check belongs to.
        /// </summary>
        public string? Group { get; set; }

        /// <summary>
        /// Whether the check counts toward the score.
        /// </summary>
        public bool? Required { get; set; }

        /// <summary>
        /// Result of the check.
        /// </summary>
        public CheckStatusEnum? Outcome
        {
            get { return _Outcome; }
            set { _Outcome = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Whether a judge decided the check.
        /// </summary>
        public bool? Judged { get; set; }

        /// <summary>
        /// Checks graded in the same call. They share its duration.
        /// Minimum 0.
        /// </summary>
        public long? ChecksInCall
        {
            get { return _ChecksInCall; }
            set { _ChecksInCall = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Judge votes.
        /// Minimum 0.
        /// </summary>
        public long? Votes
        {
            get { return _Votes; }
            set { _Votes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Share of votes that agree with the result.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? Agreement
        {
            get { return _Agreement; }
            set { _Agreement = Guard.Fraction(value); }
        }

        /// <summary>
        /// Confidence the model stated, for calibration checks.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? StatedConfidence
        {
            get { return _StatedConfidence; }
            set { _StatedConfidence = Guard.Fraction(value); }
        }

        /// <summary>
        /// False when the model said it did not know, for calibration checks.
        /// </summary>
        public bool? Answered { get; set; }

        /// <summary>
        /// Where the evidence occurs in the graded text.
        /// </summary>
        public List<TextSpan>? MatchedPositions { get; set; }

        /// <summary>
        /// Definition of the check as JSON.
        /// </summary>
        public string? Definition { get; set; }

        /// <summary>
        /// Expected value.
        /// </summary>
        public string? Expected { get; set; }

        /// <summary>
        /// Value found in the response.
        /// </summary>
        public string? Observed { get; set; }

        /// <summary>
        /// Evidence for the result.
        /// </summary>
        public string? Evidence { get; set; }
    }
}

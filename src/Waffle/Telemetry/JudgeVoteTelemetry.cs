namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One verdict of a judge.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class JudgeVoteTelemetry : TelemetryRecord
    {
        private long? _Vote = null;
        private double? _JudgeKappa = null;
        private long? _Attempts = null;
        private long? _ParseFailures = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.JudgeVote; }
        }

        /// <summary>
        /// Vote number, from 1.
        /// Minimum 0.
        /// </summary>
        public long? Vote
        {
            get { return _Vote; }
            set { _Vote = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Judge model.
        /// </summary>
        public string? JudgeModel { get; set; }

        /// <summary>
        /// Provider of the judge.
        /// </summary>
        public string? JudgeProvider { get; set; }

        /// <summary>
        /// Agreement of the judge with human labels, as Cohen's kappa.
        /// Minimum -1, maximum 1.
        /// </summary>
        public double? JudgeKappa
        {
            get { return _JudgeKappa; }
            set { _JudgeKappa = Guard.Signed(value); }
        }

        /// <summary>
        /// Version of the judge prompt.
        /// </summary>
        public string? RubricVersion { get; set; }

        /// <summary>
        /// Verdict.
        /// </summary>
        public bool? Passed { get; set; }

        /// <summary>
        /// Whether the vote matches the final result of the check.
        /// </summary>
        public bool? AgreesWithResult { get; set; }

        /// <summary>
        /// Replies asked for.
        /// Minimum 0.
        /// </summary>
        public long? Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Replies without a readable verdict.
        /// Minimum 0.
        /// </summary>
        public long? ParseFailures
        {
            get { return _ParseFailures; }
            set { _ParseFailures = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Why there was no verdict.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Criterion.
        /// </summary>
        public string? Rubric { get; set; }

        /// <summary>
        /// Evidence the judge gave.
        /// </summary>
        public string? Evidence { get; set; }

        /// <summary>
        /// Reply as the judge wrote it.
        /// </summary>
        public string? RawReply { get; set; }

        /// <summary>
        /// Prompt given to the judge.
        /// </summary>
        public string? Prompt { get; set; }
    }
}

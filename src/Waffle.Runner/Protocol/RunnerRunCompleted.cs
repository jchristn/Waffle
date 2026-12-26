namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The last message of a run. Sequenced. Sent by the runner.
    /// </summary>
    public class RunnerRunCompleted : RunnerSequencedMessage
    {
        private RunnerRunOutcomeEnum _Outcome = RunnerRunOutcomeEnum.Completed;
        private string? _Code = null;
        private string? _Reason = null;
        private int _Attempt = 1;
        private DateTime _StartedUtc = DateTime.UnixEpoch;
        private DateTime _FinishedUtc = DateTime.UnixEpoch;
        private long _Records = 0;
        private long _DroppedRecords = 0;
        private long _DroppedContent = 0;
        private long _DamagedMessages = 0;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.RunCompleted; }
        }

        /// <summary>
        /// How the run ended.
        /// Values: completed, incomplete, failed, cancelled.
        /// </summary>
        [JsonRequired]
        public RunnerRunOutcomeEnum Outcome
        {
            get { return _Outcome; }
            set { _Outcome = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Error code when the run did not complete.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? Code
        {
            get { return _Code; }
            set { _Code = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Why the run did not complete, for people.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Reason
        {
            get { return _Reason; }
            set { _Reason = RunnerGuard.Clip(value, 1024); }
        }

        /// <summary>
        /// Runner process attempt.
        /// Limits: 1 to 1000000.
        /// Default 1.
        /// </summary>
        public int Attempt
        {
            get { return _Attempt; }
            set { _Attempt = RunnerGuard.Range(value, 1, 1000000); }
        }

        /// <summary>
        /// When the attempt started.
        /// Limits: ISO 8601, UTC.
        /// </summary>
        [JsonRequired]
        public DateTime StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = RunnerGuard.Utc(value); }
        }

        /// <summary>
        /// When it ended.
        /// Limits: ISO 8601, UTC.
        /// </summary>
        [JsonRequired]
        public DateTime FinishedUtc
        {
            get { return _FinishedUtc; }
            set { _FinishedUtc = RunnerGuard.Utc(value); }
        }

        /// <summary>
        /// Records written in this attempt.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long Records
        {
            get { return _Records; }
            set { _Records = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Whether a report record was sent in this attempt.
        /// Default false.
        /// </summary>
        public bool HasReport { get; set; } = false;

        /// <summary>
        /// Whether a packs record was sent in this attempt.
        /// Default false.
        /// </summary>
        public bool HasPacks { get; set; } = false;

        /// <summary>
        /// Whether the runner keeps the finished trials, so that a new lease continues after them.
        /// Default false.
        /// </summary>
        public bool CanContinue { get; set; } = false;

        /// <summary>
        /// Whether every record was sent whole.
        /// Default true.
        /// </summary>
        public bool TelemetryComplete { get; set; } = true;

        /// <summary>
        /// Records that were dropped.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long DroppedRecords
        {
            get { return _DroppedRecords; }
            set { _DroppedRecords = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Records whose content was dropped.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long DroppedContent
        {
            get { return _DroppedContent; }
            set { _DroppedContent = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Messages that were damaged on disk.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long DamagedMessages
        {
            get { return _DamagedMessages; }
            set { _DamagedMessages = RunnerGuard.Count(value); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(StartedUtc, "startedUtc");
            RunnerGuard.Required(FinishedUtc, "finishedUtc");
        }
    }
}

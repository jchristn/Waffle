namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A run changed state. Sequenced. Sent by the runner.
    /// </summary>
    public class RunnerRunStateMessage : RunnerSequencedMessage
    {
        private RunnerRunStateEnum _State = RunnerRunStateEnum.Accepted;
        private DateTime _AtUtc = DateTime.UnixEpoch;
        private int _Attempt = 1;
        private string? _Message = null;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.RunState; }
        }

        /// <summary>
        /// New state.
        /// Values: accepted, running, pausing, paused, cancelling, waitingForSecret.
        /// </summary>
        [JsonRequired]
        public RunnerRunStateEnum State
        {
            get { return _State; }
            set { _State = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Runner clock.
        /// Limits: ISO 8601, UTC.
        /// </summary>
        [JsonRequired]
        public DateTime AtUtc
        {
            get { return _AtUtc; }
            set { _AtUtc = RunnerGuard.Utc(value); }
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
        /// Whether this attempt continues the one before it. When false on an attempt above 1, records of earlier
        /// attempts are abandoned.
        /// Default false.
        /// </summary>
        public bool Continues { get; set; } = false;

        /// <summary>
        /// Detail for people.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Message
        {
            get { return _Message; }
            set { _Message = RunnerGuard.Clip(value, 1024); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(AtUtc, "atUtc");
        }
    }
}

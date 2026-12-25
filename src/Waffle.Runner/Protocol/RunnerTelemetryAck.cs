namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Acknowledges every sequenced message up to sequence, or rejects the lease. Sent by the server.
    /// </summary>
    public class RunnerTelemetryAck : RunnerMessage
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private long _Sequence = 0;
        private string? _Code = null;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.TelemetryAck; }
        }

        /// <summary>
        /// The run.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Lease the message belongs to.
        /// Limits: 1 to 9223372036854775807.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public long LeaseEpoch
        {
            get { return _LeaseEpoch; }
            set { _LeaseEpoch = RunnerGuard.Range(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Highest sequence number stored without a gap.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long Sequence
        {
            get { return _Sequence; }
            set { _Sequence = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// False when the lease is no longer valid. The runner then stops the run and deletes its messages.
        /// Default true.
        /// </summary>
        public bool Accepted { get; set; } = true;

        /// <summary>
        /// Error code when accepted is false.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? Code
        {
            get { return _Code; }
            set { _Code = RunnerGuard.OptionalText(value, 64); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
        }
    }
}

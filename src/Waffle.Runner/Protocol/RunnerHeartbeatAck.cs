namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Answers heartbeat. Sent by the server.
    /// </summary>
    public class RunnerHeartbeatAck : RunnerMessage
    {
        private long _Sequence = 1;
        private DateTime _ServerTimeUtc = DateTime.UnixEpoch;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.HeartbeatAck; }
        }

        /// <summary>
        /// Sequence number of the heartbeat.
        /// Limits: 1 to 9223372036854775807.
        /// Default 1.
        /// </summary>
        [JsonRequired]
        public long Sequence
        {
            get { return _Sequence; }
            set { _Sequence = RunnerGuard.Range(value, 1, RunnerProtocol.MaxSequence); }
        }

        /// <summary>
        /// Server clock.
        /// Limits: ISO 8601, UTC.
        /// </summary>
        [JsonRequired]
        public DateTime ServerTimeUtc
        {
            get { return _ServerTimeUtc; }
            set { _ServerTimeUtc = RunnerGuard.Utc(value); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(ServerTimeUtc, "serverTimeUtc");
        }
    }
}

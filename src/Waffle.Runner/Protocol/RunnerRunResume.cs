namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Continues a paused run. Sent by the server.
    /// </summary>
    public class RunnerRunResume : RunnerMessage
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.RunResume; }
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

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
        }
    }
}

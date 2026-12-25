namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Stops a run at any stage. The runner sends what it has, then runCompleted. Sent by the server.
    /// </summary>
    public class RunnerRunCancel : RunnerMessage
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private string? _Reason = null;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.RunCancel; }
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
        /// Why, for people.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Reason
        {
            get { return _Reason; }
            set { _Reason = RunnerGuard.Clip(value, 1024); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
        }
    }
}

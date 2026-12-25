namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The run will not be executed. Sent by the runner.
    /// </summary>
    public class RunnerRunRefused : RunnerMessage
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private string _Code = "";
        private string? _Reason = null;
        private string? _Remedy = null;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.RunRefused; }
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
        /// Error code.
        /// Limits: 1 to 64 characters.
        /// </summary>
        [JsonRequired]
        public string Code
        {
            get { return _Code; }
            set { _Code = RunnerGuard.Text(value, 64); }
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

        /// <summary>
        /// Command on the runner that would allow the work, or null.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Remedy
        {
            get { return _Remedy; }
            set { _Remedy = RunnerGuard.Clip(value, 1024); }
        }

        /// <summary>
        /// Whether the same offer can succeed later without a change by a person.
        /// Default false.
        /// </summary>
        public bool Retryable { get; set; } = false;

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
            RunnerGuard.Required(Code, "code");
        }
    }
}

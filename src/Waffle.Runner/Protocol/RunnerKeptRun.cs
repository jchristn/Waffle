namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// A run that ended before it was complete, whose finished trials the runner still has. A new lease of it continues there.
    /// </summary>
    public class RunnerKeptRun : IRunnerValidated
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;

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
        /// Lease under which the trials were made.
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
        public void Validate()
        {
            RunnerGuard.Required(RunId, "runId");
        }
    }
}

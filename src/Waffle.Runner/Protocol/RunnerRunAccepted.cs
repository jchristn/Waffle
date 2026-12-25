namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// The run is stored on the runner and will be executed. A repeated offer gets the same answer. Sent by the
    /// runner.
    /// </summary>
    public class RunnerRunAccepted : RunnerMessage
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private RunnerRunLimits _Limits = new RunnerRunLimits();
        private int _Seed = 0;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.RunAccepted; }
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
        /// Limits that apply.
        /// </summary>
        [JsonRequired]
        public RunnerRunLimits Limits
        {
            get { return _Limits; }
            set { _Limits = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Seed of the generated cases.
        /// Limits: Int32.MinValue to Int32.MaxValue.
        /// Default 0.
        /// </summary>
        public int Seed
        {
            get { return _Seed; }
            set { _Seed = RunnerGuard.Range(value, Int32.MinValue, Int32.MaxValue); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(RunId, "runId");
            Limits.Validate();
        }
    }
}

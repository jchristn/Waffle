namespace Waffle.Runner.Protocol
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// What the runner must do with a run it holds, as the server sees it after a reconnect.
    /// </summary>
    public class RunnerRunInstruction : IRunnerValidated
    {
        private string _RunId = "";
        private long _LeaseEpoch = 1;
        private long _LastSequence = 0;
        private RunnerInstructionEnum _Action = RunnerInstructionEnum.Continue;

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
        /// Highest sequence number the server stored without a gap. Acts as an acknowledgement.
        /// Maximum RunnerProtocol.MaxSequence. A negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long LastSequence
        {
            get { return _LastSequence; }
            set { _LastSequence = RunnerGuard.Range(RunnerGuard.Count(value), 0, RunnerProtocol.MaxSequence); }
        }

        /// <summary>
        /// What to do.
        /// Values: continue, pause, cancel, discard; default continue.
        /// </summary>
        public RunnerInstructionEnum Action
        {
            get { return _Action; }
            set { _Action = RunnerGuard.Defined(value); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(RunId, "runId");
        }
    }
}

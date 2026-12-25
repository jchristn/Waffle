namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Telemetry records. Sequenced. Sent by the runner.
    /// </summary>
    public class RunnerTelemetryBatch : RunnerSequencedMessage
    {
        private List<RunnerRecord> _Records = new List<RunnerRecord>();

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.TelemetryBatch; }
        }

        /// <summary>
        /// Records in the order they were made. Empty when the messages were damaged on disk.
        /// Limits: at most 500 items.
        /// </summary>
        public List<RunnerRecord> Records
        {
            get { return _Records; }
            set { _Records = RunnerGuard.Items(value, 500); }
        }

        /// <summary>
        /// Whether this message replaces one that was damaged on disk.
        /// Default false.
        /// </summary>
        public bool Lost { get; set; } = false;

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            foreach (RunnerRecord item in Records) item.Validate();
        }
    }
}

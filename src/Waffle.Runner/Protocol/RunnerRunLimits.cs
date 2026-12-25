namespace Waffle.Runner.Protocol
{
    /// <summary>
    /// The limits that apply to an accepted run, after the local policy.
    /// </summary>
    public class RunnerRunLimits : IRunnerValidated
    {
        private int _Concurrency = 4;
        private int _MaxRunMinutes = 1440;
        private RunnerTelemetryLevelEnum _TelemetryLevel = RunnerTelemetryLevelEnum.Full;

        /// <summary>
        /// Trials at a time.
        /// Limits: 1 to 64.
        /// Default 4.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = RunnerGuard.Range(value, 1, 64); }
        }

        /// <summary>
        /// Longest time the run may take.
        /// Limits: 1 to 10080.
        /// Default 1440.
        /// </summary>
        public int MaxRunMinutes
        {
            get { return _MaxRunMinutes; }
            set { _MaxRunMinutes = RunnerGuard.Range(value, 1, 10080); }
        }

        /// <summary>
        /// Telemetry level used.
        /// Values: summary, standard, full; default full.
        /// </summary>
        public RunnerTelemetryLevelEnum TelemetryLevel
        {
            get { return _TelemetryLevel; }
            set { _TelemetryLevel = RunnerGuard.Defined(value); }
        }

        /// <inheritdoc />
        public void Validate()
        {
        }
    }
}

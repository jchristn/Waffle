namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Shows that the runner is alive. Sent by the runner.
    /// </summary>
    public class RunnerHeartbeat : RunnerMessage
    {
        private long _Sequence = 1;
        private DateTime _SentUtc = DateTime.UnixEpoch;
        private List<RunnerActiveRun> _ActiveRuns = new List<RunnerActiveRun>();
        private List<RunnerKeptRun> _KeptRuns = new List<RunnerKeptRun>();
        private double? _RoundTripMs = null;
        private int _Reconnects = 0;
        private int _FreeRuns = 0;
        private long _SpoolBytes = 0;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.Heartbeat; }
        }

        /// <summary>
        /// Rises by 1 with each heartbeat of a link, from 1.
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
        /// Runner clock.
        /// Limits: ISO 8601, UTC.
        /// </summary>
        [JsonRequired]
        public DateTime SentUtc
        {
            get { return _SentUtc; }
            set { _SentUtc = RunnerGuard.Utc(value); }
        }

        /// <summary>
        /// Every run whose messages are not all acknowledged, with progress.
        /// Limits: at most 1000 items.
        /// </summary>
        public List<RunnerActiveRun> ActiveRuns
        {
            get { return _ActiveRuns; }
            set { _ActiveRuns = RunnerGuard.Items(value, 1000); }
        }

        /// <summary>
        /// Runs that ended before they were complete and can continue here under a new lease, also those whose end is not acknowledged.
        /// Limits: at most 1000 items.
        /// </summary>
        public List<RunnerKeptRun> KeptRuns
        {
            get { return _KeptRuns; }
            set { _KeptRuns = RunnerGuard.Items(value, 1000); }
        }

        /// <summary>
        /// Time the last answered heartbeat took.
        /// Limits: 0 or more.
        /// </summary>
        public double? RoundTripMs
        {
            get { return _RoundTripMs; }
            set { _RoundTripMs = RunnerGuard.Measured(value); }
        }

        /// <summary>
        /// Links made since the runner started, less one.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int Reconnects
        {
            get { return _Reconnects; }
            set { _Reconnects = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Runs the runner could accept now.
        /// Limits: 0 to 64.
        /// Default 0.
        /// </summary>
        public int FreeRuns
        {
            get { return _FreeRuns; }
            set { _FreeRuns = RunnerGuard.Range(value, 0, 64); }
        }

        /// <summary>
        /// Bytes waiting on disk.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long SpoolBytes
        {
            get { return _SpoolBytes; }
            set { _SpoolBytes = RunnerGuard.Count(value); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(SentUtc, "sentUtc");
            foreach (RunnerActiveRun item in ActiveRuns) item.Validate();
            foreach (RunnerKeptRun item in KeptRuns) item.Validate();
        }
    }
}

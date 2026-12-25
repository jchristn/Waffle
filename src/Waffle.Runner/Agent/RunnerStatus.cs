namespace Waffle.Runner.Agent
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Runner.Link;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// What a running runner last wrote about itself, for waffle runner status.
    /// </summary>
    public class RunnerStatus
    {
        private int _ProcessId = 0;
        private RunnerLinkStateEnum _Link = RunnerLinkStateEnum.Stopped;
        private double? _ClockDifferenceSeconds = null;
        private string _WaffleVersion = "";
        private string _Server = "";
        private string _RunnerId = "";
        private DateTime _UpdatedUtc = DateTime.UnixEpoch;
        private DateTime? _ConnectedUtc = null;
        private int _Reconnects = 0;
        private double? _RoundTripMs = null;
        private long _SpoolBytes = 0;
        private List<RunnerActiveRun> _Runs = new List<RunnerActiveRun>();

        /// <summary>
        /// Process id.
        /// Default 0, minimum 0.
        /// </summary>
        public int ProcessId
        {
            get { return _ProcessId; }
            set { _ProcessId = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Waffle version.
        /// Not null.
        /// </summary>
        public string WaffleVersion
        {
            get { return _WaffleVersion; }
            set { _WaffleVersion = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Server address.
        /// Not null.
        /// </summary>
        public string Server
        {
            get { return _Server; }
            set { _Server = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// Runner id.
        /// Not null.
        /// </summary>
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = RunnerGuard.NotNull(value); }
        }

        /// <summary>
        /// State of the link.
        /// </summary>
        [JsonConverter(typeof(RunnerEnumConverter<RunnerLinkStateEnum>))]
        public RunnerLinkStateEnum Link
        {
            get { return _Link; }
            set { _Link = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Error code of the last failure, or null.
        /// </summary>
        public string? Code { get; set; }

        /// <summary>
        /// Reason of the last failure, or null.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// When this was written, in UTC.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = RunnerGuard.Utc(value); }
        }

        /// <summary>
        /// When the current link opened, in UTC, or null.
        /// </summary>
        public DateTime? ConnectedUtc
        {
            get { return _ConnectedUtc; }
            set { _ConnectedUtc = RunnerGuard.Utc(value); }
        }

        /// <summary>
        /// Links opened since the start, less one.
        /// Default 0, minimum 0.
        /// </summary>
        public int Reconnects
        {
            get { return _Reconnects; }
            set { _Reconnects = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Round trip of the last heartbeat, or null.
        /// </summary>
        public double? RoundTripMs
        {
            get { return _RoundTripMs; }
            set { _RoundTripMs = RunnerGuard.Measured(value); }
        }

        /// <summary>
        /// Server clock less runner clock, or null when no server answered. Any finite value is valid; another one becomes null.
        /// </summary>
        public double? ClockDifferenceSeconds
        {
            get { return _ClockDifferenceSeconds; }
            set { _ClockDifferenceSeconds = value == null || Double.IsFinite(value.Value) ? value : null; }
        }

        /// <summary>
        /// Bytes of unsent messages.
        /// Default 0, minimum 0.
        /// </summary>
        public long SpoolBytes
        {
            get { return _SpoolBytes; }
            set { _SpoolBytes = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Runs that are held.
        /// Not null.
        /// </summary>
        public List<RunnerActiveRun> Runs
        {
            get { return _Runs; }
            set { _Runs = RunnerGuard.Items(value, 100000); }
        }
    }
}

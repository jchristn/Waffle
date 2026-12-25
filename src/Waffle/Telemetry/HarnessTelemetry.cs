namespace Waffle.Telemetry
{
    using System;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One episode of an agent harness.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class HarnessTelemetry : TelemetryUsage
    {
        private double? _ProcessStartMs = null;
        private double? _FirstEventMs = null;
        private long? _Events = null;
        private long? _ReportedTurns = null;
        private long? _ReportedToolCalls = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Harness; }
        }

        /// <summary>
        /// Harness adapter.
        /// </summary>
        public string? Adapter { get; set; }

        /// <summary>
        /// Harness version.
        /// </summary>
        public string? Version { get; set; }

        /// <summary>
        /// The harness's id for its session.
        /// </summary>
        public string? SessionId { get; set; }

        /// <summary>
        /// Model the harness said it used.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Whether the harness continued an earlier episode.
        /// </summary>
        public bool? Resumed { get; set; }

        /// <summary>
        /// When the process was started.
        /// </summary>
        public DateTime? ProcessStartedUtc { get; set; }

        /// <summary>
        /// Time taken to start the process.
        /// Minimum 0.
        /// </summary>
        public double? ProcessStartMs
        {
            get { return _ProcessStartMs; }
            set { _ProcessStartMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time from the start of the process to its first event.
        /// Minimum 0.
        /// </summary>
        public double? FirstEventMs
        {
            get { return _FirstEventMs; }
            set { _FirstEventMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Events recorded.
        /// Minimum 0.
        /// </summary>
        public long? Events
        {
            get { return _Events; }
            set { _Events = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Turns the harness reported.
        /// Minimum 0.
        /// </summary>
        public long? ReportedTurns
        {
            get { return _ReportedTurns; }
            set { _ReportedTurns = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls the harness reported.
        /// Minimum 0.
        /// </summary>
        public long? ReportedToolCalls
        {
            get { return _ReportedToolCalls; }
            set { _ReportedToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Exit code.
        /// Any value is valid.
        /// </summary>
        public long? ExitCode { get; set; }

        /// <summary>
        /// Whether the time limit stopped the harness.
        /// </summary>
        public bool? TimedOut { get; set; }

        /// <summary>
        /// Error message.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Final message.
        /// </summary>
        public string? FinalMessage { get; set; }

        /// <summary>
        /// Prompt given to the harness.
        /// </summary>
        public string? Prompt { get; set; }

        /// <summary>
        /// Standard error.
        /// </summary>
        public string? Stderr { get; set; }
    }
}

namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One event from a harness's output stream.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class HarnessEventTelemetry : TelemetryRecord
    {
        private long? _Index = null;
        private double? _EventOffsetMs = null;
        private long? _Bytes = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.HarnessEvent; }
        }

        /// <summary>
        /// Zero-based position in the stream.
        /// Minimum 0.
        /// </summary>
        public long? Index
        {
            get { return _Index; }
            set { _Index = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Event type as the harness names it.
        /// </summary>
        public string? Type { get; set; }

        /// <summary>
        /// Time since the process was started.
        /// Minimum 0.
        /// </summary>
        public double? EventOffsetMs
        {
            get { return _EventOffsetMs; }
            set { _EventOffsetMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool the event is about.
        /// </summary>
        public string? ToolName { get; set; }

        /// <summary>
        /// Size of the event.
        /// Minimum 0.
        /// </summary>
        public long? Bytes
        {
            get { return _Bytes; }
            set { _Bytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Event as the harness wrote it.
        /// </summary>
        public string? Body { get; set; }
    }
}

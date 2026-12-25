namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Something that happened at a point in time.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class EventTelemetry : TelemetryRecord
    {
        private TelemetryEventEnum? _EventType = null;
        private double? _DelayMs = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Event; }
        }

        /// <summary>
        /// What happened.
        /// </summary>
        public TelemetryEventEnum? EventType
        {
            get { return _EventType; }
            set { _EventType = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Message { get; set; }

        /// <summary>
        /// Name of the limit that was reached.
        /// </summary>
        public string? Limit { get; set; }

        /// <summary>
        /// Wait that followed.
        /// Minimum 0.
        /// </summary>
        public double? DelayMs
        {
            get { return _DelayMs; }
            set { _DelayMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Further details.
        /// </summary>
        public Dictionary<string, string>? Attributes { get; set; }
    }
}

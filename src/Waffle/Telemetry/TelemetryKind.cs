namespace Waffle.Telemetry
{
    /// <summary>
    /// One kind of record in the telemetry catalog. Thread safe (immutable).
    /// </summary>
    public class TelemetryKind
    {
        /// <summary>
        /// The kind.
        /// </summary>
        public TelemetryRecordKindEnum Kind { get; }

        /// <summary>
        /// Lowest capture level that writes such records.
        /// </summary>
        public TelemetryLevelEnum Level { get; }

        /// <summary>
        /// What the record describes.
        /// </summary>
        public string Description { get; }

        internal TelemetryKind(TelemetryRecordKindEnum kind, TelemetryLevelEnum level, string description)
        {
            Kind = Guard.Defined(kind, nameof(kind));
            Level = Guard.Defined(level, nameof(level));
            Description = Guard.NotBlank(description, nameof(description));
        }
    }
}

namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One field of the telemetry catalog. Thread safe (immutable).
    /// </summary>
    public class TelemetryField
    {
        /// <summary>
        /// Kind of record that has the field, or null for a field that every record has.
        /// </summary>
        public TelemetryRecordKindEnum? Kind { get; }

        /// <summary>
        /// Name in JSON, for example firstOutputMs.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Type of the value.
        /// </summary>
        public TelemetryFieldTypeEnum Type { get; }

        /// <summary>
        /// Unit, or empty.
        /// </summary>
        public string Unit { get; }

        /// <summary>
        /// Lowest capture level that records the field.
        /// </summary>
        public TelemetryLevelEnum Level { get; }

        /// <summary>
        /// Where the value comes from unless the record says otherwise.
        /// </summary>
        public TelemetryOriginEnum Source { get; }

        /// <summary>
        /// How private the value is.
        /// </summary>
        public TelemetrySensitivityEnum Sensitivity { get; }

        /// <summary>
        /// What the value means.
        /// </summary>
        public string Description { get; }

        /// <summary>
        /// Values the field can have, or empty when it is not limited to a list.
        /// </summary>
        public IReadOnlyList<string> AllowedValues { get; }

        /// <summary>
        /// Whether every record of the kind has a value, so that no reason for a missing one is ever given.
        /// </summary>
        public bool Always { get; }

        internal TelemetryField(TelemetryRecordKindEnum? kind, string name, TelemetryFieldTypeEnum type, string unit, TelemetryLevelEnum level, TelemetryOriginEnum source, TelemetrySensitivityEnum sensitivity, string description, IReadOnlyList<string>? allowed, bool always)
        {
            Kind = kind;
            Name = Guard.NotBlank(name, nameof(name));
            Type = Guard.Defined(type, nameof(type));
            Unit = Guard.NotNull(unit, nameof(unit));
            Level = Guard.Defined(level, nameof(level));
            Source = Guard.Defined(source, nameof(source));
            Sensitivity = Guard.Defined(sensitivity, nameof(sensitivity));
            Description = Guard.NotBlank(description, nameof(description));
            AllowedValues = allowed ?? Array.Empty<string>();
            Always = always;
        }

        internal TelemetryField For(TelemetryRecordKindEnum kind)
        {
            return new TelemetryField(kind, Name, Type, Unit, Level, Source, Sensitivity, Description, AllowedValues, Always);
        }
    }
}

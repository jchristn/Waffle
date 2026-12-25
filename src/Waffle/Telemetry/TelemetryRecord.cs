namespace Waffle.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// What every telemetry record has. Records form a tree: a parent is always written before its first child. A record
    /// that has children is written twice, first with status Running and then complete, under the same id. Not thread safe.
    /// </summary>
    [JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
    [JsonDerivedType(typeof(RunTelemetry), "Run")]
    [JsonDerivedType(typeof(PhaseTelemetry), "Phase")]
    [JsonDerivedType(typeof(CaseTelemetry), "Case")]
    [JsonDerivedType(typeof(TrialTelemetry), "Trial")]
    [JsonDerivedType(typeof(SessionTelemetry), "Session")]
    [JsonDerivedType(typeof(TurnTelemetry), "Turn")]
    [JsonDerivedType(typeof(RequestTelemetry), "Request")]
    [JsonDerivedType(typeof(AttemptTelemetry), "Attempt")]
    [JsonDerivedType(typeof(ToolCallTelemetry), "ToolCall")]
    [JsonDerivedType(typeof(WorkspaceCommandTelemetry), "WorkspaceCommand")]
    [JsonDerivedType(typeof(FileChangeTelemetry), "FileChange")]
    [JsonDerivedType(typeof(HarnessTelemetry), "Harness")]
    [JsonDerivedType(typeof(HarnessEventTelemetry), "HarnessEvent")]
    [JsonDerivedType(typeof(CheckTelemetry), "Check")]
    [JsonDerivedType(typeof(JudgeVoteTelemetry), "JudgeVote")]
    [JsonDerivedType(typeof(PerformanceSampleTelemetry), "PerformanceSample")]
    [JsonDerivedType(typeof(EventTelemetry), "Event")]
    [JsonDerivedType(typeof(ScoringTelemetry), "Scoring")]
    public abstract class TelemetryRecord
    {
        /// <summary>
        /// Version of the record format.
        /// </summary>
        public const string CurrentSchemaVersion = "1.0";

        private string _Id = "";
        private string _RunId = "";
        private string _SchemaVersion = CurrentSchemaVersion;
        private long _Sequence = 0;
        private double _OffsetMs = 0;
        private double? _DurationMs = null;
        private long? _Trial = null;
        private TelemetryStatusEnum _Status = TelemetryStatusEnum.Ok;

        /// <summary>
        /// Kind of record. In JSON it is the first property.
        /// </summary>
        [JsonIgnore]
        public abstract TelemetryRecordKindEnum Kind { get; }

        /// <summary>
        /// Id, unique within the run and the same each time the same work is recorded. Null becomes empty; the recorder
        /// fills it.
        /// </summary>
        [JsonPropertyOrder(-20)]
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Id of the parent record, or null for the run.
        /// </summary>
        [JsonPropertyOrder(-19)]
        public string? ParentId { get; set; }

        /// <summary>
        /// Run the record belongs to. Null becomes empty; the recorder fills it.
        /// </summary>
        [JsonPropertyOrder(-18)]
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Position in the run's stream of records, from 1. A gap means that a record was lost. Default 0, minimum 0; lower
        /// values become 0.
        /// </summary>
        [JsonPropertyOrder(-17)]
        public long Sequence
        {
            get { return _Sequence; }
            set { _Sequence = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Format version. Default 1.0. Null becomes the default.
        /// </summary>
        [JsonPropertyOrder(-16)]
        public string SchemaVersion
        {
            get { return _SchemaVersion; }
            set { _SchemaVersion = value ?? CurrentSchemaVersion; }
        }

        /// <summary>
        /// When the work started, in UTC.
        /// </summary>
        [JsonPropertyOrder(-15)]
        public DateTime StartUtc { get; set; } = default;

        /// <summary>
        /// Start in milliseconds after the start of the run, from a clock that never goes back. Default 0, minimum 0; lower
        /// values become 0.
        /// </summary>
        [JsonPropertyOrder(-14)]
        public double OffsetMs
        {
            get { return _OffsetMs; }
            set { _OffsetMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration in milliseconds. Null for work that has not finished and for events. Minimum 0; lower values become 0.
        /// </summary>
        [JsonPropertyOrder(-13)]
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// How the work ended. Default Ok.
        /// </summary>
        [JsonPropertyOrder(-12)]
        public TelemetryStatusEnum Status
        {
            get { return _Status; }
            set { _Status = Guard.Defined(value); }
        }

        /// <summary>
        /// Case the record belongs to, or null.
        /// </summary>
        [JsonPropertyOrder(-11)]
        public string? CaseId { get; set; }

        /// <summary>
        /// Trial number the record belongs to, from 1, or null. Minimum 0; lower values become 0.
        /// </summary>
        [JsonPropertyOrder(-10)]
        public long? Trial
        {
            get { return _Trial; }
            set { _Trial = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Why fields have no value, by field name. Null when none are missing. The recorder removes the reason of a field that
        /// has a value.
        /// </summary>
        [JsonPropertyOrder(100)]
        public Dictionary<string, TelemetryMissingEnum>? Missing { get; set; }

        /// <summary>
        /// Origins that differ from the ones in the catalog, by field name. Null when none differ.
        /// </summary>
        [JsonPropertyOrder(101)]
        public Dictionary<string, TelemetryOriginEnum>? Origins { get; set; }

        /// <summary>
        /// Size and hash of each content field, by field name. Null when there was no content.
        /// </summary>
        [JsonPropertyOrder(102)]
        public Dictionary<string, TelemetryContent>? Content { get; set; }

        /// <summary>
        /// Say why fields have no value. A reason that was already given is replaced. Fields that have a value ignore it.
        /// </summary>
        /// <param name="reason">Reason.</param>
        /// <param name="fields">Field names. Not null.</param>
        /// <exception cref="ArgumentNullException">Fields or one of the names is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Unknown reason.</exception>
        public void SetMissing(TelemetryMissingEnum reason, params string[] fields)
        {
            ArgumentNullException.ThrowIfNull(fields);
            Guard.Defined(reason, nameof(reason));
            Missing ??= new Dictionary<string, TelemetryMissingEnum>(StringComparer.Ordinal);
            foreach (string f in fields) Missing[Guard.NotBlank(f, nameof(fields))] = reason;
        }

        /// <summary>
        /// Say where values came from, when that differs from the catalog.
        /// </summary>
        /// <param name="origin">Origin.</param>
        /// <param name="fields">Field names. Not null.</param>
        /// <exception cref="ArgumentNullException">Fields or one of the names is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Unknown origin.</exception>
        public void SetOrigin(TelemetryOriginEnum origin, params string[] fields)
        {
            ArgumentNullException.ThrowIfNull(fields);
            Guard.Defined(origin, nameof(origin));
            Origins ??= new Dictionary<string, TelemetryOriginEnum>(StringComparer.Ordinal);
            foreach (string f in fields) Origins[Guard.NotBlank(f, nameof(fields))] = origin;
        }

        /// <summary>
        /// Where a field's value came from: the origin on this record, or else the one in the catalog.
        /// </summary>
        /// <param name="field">Field name. Not null.</param>
        /// <returns>Origin, or null for a field this kind of record does not have.</returns>
        /// <exception cref="ArgumentNullException">Field is null.</exception>
        public TelemetryOriginEnum? OriginOf(string field)
        {
            ArgumentNullException.ThrowIfNull(field);
            TelemetryOriginEnum origin;
            if (Origins != null && Origins.TryGetValue(field, out origin)) return origin;
            return TelemetryCatalog.Find(Kind, field)?.Source;
        }

        internal TelemetryRecord ShallowCopy()
        {
            return (TelemetryRecord)MemberwiseClone();
        }
    }
}

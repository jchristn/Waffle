namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One file that was created, changed or deleted.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class FileChangeTelemetry : TelemetryRecord
    {
        private FileOperationEnum? _Operation = null;
        private long? _BytesBefore = null;
        private long? _BytesAfter = null;
        private long? _LinesBefore = null;
        private long? _LinesAfter = null;
        private long? _LinesAdded = null;
        private long? _LinesRemoved = null;
        private LineEndingEnum? _LineEndingsBefore = null;
        private LineEndingEnum? _LineEndingsAfter = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.FileChange; }
        }

        /// <summary>
        /// Path within the workspace.
        /// </summary>
        public string? Path { get; set; }

        /// <summary>
        /// What happened to the file.
        /// </summary>
        public FileOperationEnum? Operation
        {
            get { return _Operation; }
            set { _Operation = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Size before.
        /// Minimum 0.
        /// </summary>
        public long? BytesBefore
        {
            get { return _BytesBefore; }
            set { _BytesBefore = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size after.
        /// Minimum 0.
        /// </summary>
        public long? BytesAfter
        {
            get { return _BytesAfter; }
            set { _BytesAfter = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// SHA-256 before.
        /// </summary>
        public string? HashBefore { get; set; }

        /// <summary>
        /// SHA-256 after.
        /// </summary>
        public string? HashAfter { get; set; }

        /// <summary>
        /// Whether either version is not text.
        /// </summary>
        public bool? Binary { get; set; }

        /// <summary>
        /// Lines before.
        /// Minimum 0.
        /// </summary>
        public long? LinesBefore
        {
            get { return _LinesBefore; }
            set { _LinesBefore = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Lines after.
        /// Minimum 0.
        /// </summary>
        public long? LinesAfter
        {
            get { return _LinesAfter; }
            set { _LinesAfter = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Lines added.
        /// Minimum 0.
        /// </summary>
        public long? LinesAdded
        {
            get { return _LinesAdded; }
            set { _LinesAdded = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Lines removed.
        /// Minimum 0.
        /// </summary>
        public long? LinesRemoved
        {
            get { return _LinesRemoved; }
            set { _LinesRemoved = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the file began with a byte order mark before.
        /// </summary>
        public bool? ByteOrderMarkBefore { get; set; }

        /// <summary>
        /// Whether the file begins with a byte order mark after.
        /// </summary>
        public bool? ByteOrderMarkAfter { get; set; }

        /// <summary>
        /// Line endings before.
        /// </summary>
        public LineEndingEnum? LineEndingsBefore
        {
            get { return _LineEndingsBefore; }
            set { _LineEndingsBefore = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Line endings after.
        /// </summary>
        public LineEndingEnum? LineEndingsAfter
        {
            get { return _LineEndingsAfter; }
            set { _LineEndingsAfter = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Changed lines, each after a minus or plus sign.
        /// </summary>
        public string? Diff { get; set; }
    }
}

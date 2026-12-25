namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One conversation of a trial.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class SessionTelemetry : TelemetryRecord
    {
        private long? _Index = null;
        private long? _Turns = null;
        private long? _SystemPromptBytes = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Session; }
        }

        /// <summary>
        /// Zero-based position in the case.
        /// Minimum 0.
        /// </summary>
        public long? Index
        {
            get { return _Index; }
            set { _Index = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// User turns in the session.
        /// Minimum 0.
        /// </summary>
        public long? Turns
        {
            get { return _Turns; }
            set { _Turns = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Names of the tools on offer.
        /// </summary>
        public List<string>? ToolsOffered { get; set; }

        /// <summary>
        /// Id of the workspace or sandbox.
        /// </summary>
        public string? WorkspaceId { get; set; }

        /// <summary>
        /// Label of the computer that holds the workspace.
        /// </summary>
        public string? WorkspaceHost { get; set; }

        /// <summary>
        /// Local folder of the workspace.
        /// </summary>
        public string? WorkspacePath { get; set; }

        /// <summary>
        /// Whether an earlier session was continued.
        /// </summary>
        public bool? Resumed { get; set; }

        /// <summary>
        /// Size of the system prompt.
        /// Minimum 0.
        /// </summary>
        public long? SystemPromptBytes
        {
            get { return _SystemPromptBytes; }
            set { _SystemPromptBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// System prompt.
        /// </summary>
        public string? SystemPrompt { get; set; }
    }
}

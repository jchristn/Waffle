namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One tool call and its result.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class ToolCallTelemetry : TelemetryRecord
    {
        private long? _Step = null;
        private long? _ArgumentsBytes = null;
        private double? _ArgumentParseMs = null;
        private long? _ResultBytes = null;
        private long? _RepeatedCalls = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.ToolCall; }
        }

        /// <summary>
        /// Tool.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// Id the model gave the call.
        /// </summary>
        public string? CallId { get; set; }

        /// <summary>
        /// Zero-based round of tool calls within the turn.
        /// Minimum 0.
        /// </summary>
        public long? Step
        {
            get { return _Step; }
            set { _Step = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the arguments.
        /// Minimum 0.
        /// </summary>
        public long? ArgumentsBytes
        {
            get { return _ArgumentsBytes; }
            set { _ArgumentsBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time taken to read the arguments.
        /// Minimum 0.
        /// </summary>
        public double? ArgumentParseMs
        {
            get { return _ArgumentParseMs; }
            set { _ArgumentParseMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the tool exists and its arguments could be read.
        /// </summary>
        public bool? Valid { get; set; }

        /// <summary>
        /// Size of the result.
        /// Minimum 0.
        /// </summary>
        public long? ResultBytes
        {
            get { return _ResultBytes; }
            set { _ResultBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the tool reported an error.
        /// </summary>
        public bool? IsError { get; set; }

        /// <summary>
        /// Exit code of tools that behave like commands.
        /// Any value is valid.
        /// </summary>
        public long? ExitCode { get; set; }

        /// <summary>
        /// Earlier calls in this trial with the same tool and arguments.
        /// Minimum 0.
        /// </summary>
        public long? RepeatedCalls
        {
            get { return _RepeatedCalls; }
            set { _RepeatedCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Arguments as the model sent them.
        /// </summary>
        public string? Arguments { get; set; }

        /// <summary>
        /// Result given to the model.
        /// </summary>
        public string? Result { get; set; }
    }
}

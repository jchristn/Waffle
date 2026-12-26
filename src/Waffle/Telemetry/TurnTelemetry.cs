namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One user message and everything the model did to answer it.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class TurnTelemetry : TelemetryUsage
    {
        private long? _Index = null;
        private long? _InputBytes = null;
        private long? _OutputBytes = null;
        private double? _ModelMs = null;
        private double? _ToolMs = null;
        private long? _ToolSteps = null;
        private long? _ToolCalls = null;
        private long? _Requests = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Turn; }
        }

        /// <summary>
        /// Zero-based position in the session.
        /// Minimum 0.
        /// </summary>
        public long? Index
        {
            get { return _Index; }
            set { _Index = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the user message.
        /// Minimum 0.
        /// </summary>
        public long? InputBytes
        {
            get { return _InputBytes; }
            set { _InputBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the final answer.
        /// Minimum 0.
        /// </summary>
        public long? OutputBytes
        {
            get { return _OutputBytes; }
            set { _OutputBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time the subject took to respond, waits inside Waffle left out.
        /// Minimum 0.
        /// </summary>
        public double? ModelMs
        {
            get { return _ModelMs; }
            set { _ModelMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent in tool calls.
        /// Minimum 0.
        /// </summary>
        public double? ToolMs
        {
            get { return _ToolMs; }
            set { _ToolMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Rounds of tool calls.
        /// Minimum 0.
        /// </summary>
        public long? ToolSteps
        {
            get { return _ToolSteps; }
            set { _ToolSteps = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls.
        /// Minimum 0.
        /// </summary>
        public long? ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests.
        /// Minimum 0.
        /// </summary>
        public long? Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the limit on tool rounds ended the turn.
        /// </summary>
        public bool? IterationLimitReached { get; set; }

        /// <summary>
        /// User message.
        /// </summary>
        public string? UserText { get; set; }

        /// <summary>
        /// Final answer.
        /// </summary>
        public string? FinalText { get; set; }
    }
}

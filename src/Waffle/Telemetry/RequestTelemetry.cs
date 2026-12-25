namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;
    using Waffle.Hosting;
    using Waffle.Subjects;

    /// <summary>
    /// One logical request. Its attempts are its children.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class RequestTelemetry : TelemetryUsage
    {
        private RequestPurposeEnum? _Purpose = null;
        private double? _Temperature = null;
        private double? _TopP = null;
        private long? _MaxTokens = null;
        private long? _ToolDefinitions = null;
        private long? _ToolDefinitionBytes = null;
        private long? _Messages = null;
        private long? _EstimatedInputTokens = null;
        private StreamingModeEnum? _StreamingMode = null;
        private long? _AttemptTimeoutSeconds = null;
        private long? _FirstOutputTimeoutSeconds = null;
        private long? _IdleTimeoutSeconds = null;
        private long? _Attempts = null;
        private long? _Retries = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Request; }
        }

        /// <summary>
        /// Why the request was sent.
        /// </summary>
        public RequestPurposeEnum? Purpose
        {
            get { return _Purpose; }
            set { _Purpose = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Provider.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Model asked for.
        /// </summary>
        public string? RequestedModel { get; set; }

        /// <summary>
        /// Model the endpoint said it used.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Host and port.
        /// </summary>
        public string? EndpointHost { get; set; }

        /// <summary>
        /// Temperature sent.
        /// Minimum 0.
        /// </summary>
        public double? Temperature
        {
            get { return _Temperature; }
            set { _Temperature = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Nucleus sampling value sent.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? TopP
        {
            get { return _TopP; }
            set { _TopP = Guard.Fraction(value); }
        }

        /// <summary>
        /// Output limit sent.
        /// Minimum 0.
        /// </summary>
        public long? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Reasoning effort sent.
        /// </summary>
        public string? ReasoningEffort { get; set; }

        /// <summary>
        /// Sampling seed sent.
        /// Any value is valid.
        /// </summary>
        public long? SamplingSeed { get; set; }

        /// <summary>
        /// Tools described in the request.
        /// Minimum 0.
        /// </summary>
        public long? ToolDefinitions
        {
            get { return _ToolDefinitions; }
            set { _ToolDefinitions = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of the tool names, descriptions and schemas.
        /// Minimum 0.
        /// </summary>
        public long? ToolDefinitionBytes
        {
            get { return _ToolDefinitionBytes; }
            set { _ToolDefinitionBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Messages in the conversation so far, without the system prompt.
        /// Minimum 0.
        /// </summary>
        public long? Messages
        {
            get { return _Messages; }
            set { _Messages = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens at four characters per token.
        /// Minimum 0.
        /// </summary>
        public long? EstimatedInputTokens
        {
            get { return _EstimatedInputTokens; }
            set { _EstimatedInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether streaming was asked for.
        /// </summary>
        public StreamingModeEnum? StreamingMode
        {
            get { return _StreamingMode; }
            set { _StreamingMode = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Limit for one attempt.
        /// Minimum 0.
        /// </summary>
        public long? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Limit for the first output.
        /// Minimum 0.
        /// </summary>
        public long? FirstOutputTimeoutSeconds
        {
            get { return _FirstOutputTimeoutSeconds; }
            set { _FirstOutputTimeoutSeconds = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Limit for silence in a stream.
        /// Minimum 0.
        /// </summary>
        public long? IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts made.
        /// Minimum 0.
        /// </summary>
        public long? Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts that were repeated after a failure.
        /// Minimum 0.
        /// </summary>
        public long? Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Finish reason of the last attempt.
        /// </summary>
        public string? FinishReason { get; set; }

        /// <summary>
        /// What kept the request from being sent, one of <see cref="RequestRefusals" />. Null when nothing did.
        /// </summary>
        public string? RefusedBy { get; set; }

        /// <summary>
        /// Request body. Attempts that sent the same body refer to this one.
        /// </summary>
        public string? RequestBody { get; set; }
    }
}

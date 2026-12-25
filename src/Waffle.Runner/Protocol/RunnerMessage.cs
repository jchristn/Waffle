namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A message on the link between a server and a runner. Read and write messages with RunnerProtocol. Not thread safe.
    /// </summary>
    public abstract class RunnerMessage : IRunnerValidated
    {
        private string? _CorrelationId = null;
        private string? _TraceParent = null;

        /// <summary>
        /// Message type, one of RunnerMessageTypes.
        /// </summary>
        [JsonPropertyOrder(-10)]
        public abstract string Type { get; }

        /// <summary>
        /// Ties an answer to its request, or null.
        /// Limits: 1 to 128 printable characters.
        /// </summary>
        [JsonPropertyOrder(-9)]
        public string? CorrelationId
        {
            get { return _CorrelationId; }
            set { _CorrelationId = RunnerGuard.OptionalName(value, 128); }
        }

        /// <summary>
        /// W3C trace context, or null.
        /// Limits: 55 characters, version 00.
        /// </summary>
        [JsonPropertyOrder(-8)]
        public string? TraceParent
        {
            get { return _TraceParent; }
            set { _TraceParent = RunnerGuard.TraceParent(value); }
        }

        /// <inheritdoc />
        public virtual void Validate()
        {
        }
    }
}

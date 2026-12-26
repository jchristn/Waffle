namespace Waffle.Runner.Protocol
{
    using System;

    /// <summary>
    /// Answers subjectTest with the same correlationId. Sent by the runner.
    /// </summary>
    public class RunnerSubjectTestResult : RunnerMessage
    {
        private string? _Code = null;
        private string? _Reason = null;
        private string? _Remedy = null;
        private string? _ServedModel = null;
        private long _DurationMs = 0;
        private string? _Reply = null;
        private string? _ToolCalling = null;
        private double? _FirstOutputMs = null;
        private double? _OutputTokensPerSecond = null;
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private long? _ReasoningTokens = null;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.SubjectTestResult; }
        }

        /// <summary>
        /// Whether the model answered.
        /// Default false.
        /// </summary>
        public bool Success { get; set; } = false;

        /// <summary>
        /// Error code of a failure.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? Code
        {
            get { return _Code; }
            set { _Code = RunnerGuard.OptionalText(value, 64); }
        }

        /// <summary>
        /// Why it failed, for people.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Reason
        {
            get { return _Reason; }
            set { _Reason = RunnerGuard.Clip(value, 1024); }
        }

        /// <summary>
        /// Command on the runner that would allow the work, or null.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Remedy
        {
            get { return _Remedy; }
            set { _Remedy = RunnerGuard.Clip(value, 1024); }
        }

        /// <summary>
        /// Model name the endpoint reported.
        /// Limits: at most 256 characters.
        /// </summary>
        public string? ServedModel
        {
            get { return _ServedModel; }
            set { _ServedModel = RunnerGuard.OptionalText(value, 256); }
        }

        /// <summary>
        /// Time taken.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Start of the reply.
        /// Limits: cut at 1000 characters.
        /// </summary>
        public string? Reply
        {
            get { return _Reply; }
            set { _Reply = RunnerGuard.Clip(value, 1000); }
        }

        /// <summary>
        /// Time to the first output in milliseconds, or null when the reply was not streamed.
        /// </summary>
        public double? FirstOutputMs
        {
            get { return _FirstOutputMs; }
            set { _FirstOutputMs = value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Output tokens per second after the first output, or null when it could not be measured.
        /// </summary>
        public double? OutputTokensPerSecond
        {
            get { return _OutputTokensPerSecond; }
            set { _OutputTokensPerSecond = value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Input tokens the endpoint reported, or null.
        /// </summary>
        public long? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = value == null ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Output tokens the endpoint reported, with those for reasoning, or null.
        /// </summary>
        public long? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = value == null ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// Reasoning tokens the endpoint reported, or null.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = value == null ? null : Math.Max(0, value.Value); }
        }

        /// <summary>
        /// What the test found out about tool calls, or null.
        /// Limits: at most 64 characters.
        /// </summary>
        public string? ToolCalling
        {
            get { return _ToolCalling; }
            set { _ToolCalling = RunnerGuard.OptionalText(value, 64); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(CorrelationId, "correlationId");
        }
    }
}

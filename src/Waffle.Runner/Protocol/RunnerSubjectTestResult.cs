namespace Waffle.Runner.Protocol
{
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
        /// Limits: cut at 256 characters.
        /// </summary>
        public string? Reply
        {
            get { return _Reply; }
            set { _Reply = RunnerGuard.Clip(value, 256); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(CorrelationId, "correlationId");
        }
    }
}

namespace Waffle.Runner.Protocol
{
    using System.Collections.Generic;

    /// <summary>
    /// Answers modelList with the same correlationId. Sent by the runner.
    /// </summary>
    public class RunnerModelListResult : RunnerMessage
    {
        private string? _Code = null;
        private string? _Reason = null;
        private string? _Remedy = null;
        private List<string> _Models = new List<string>();

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.ModelListResult; }
        }

        /// <summary>
        /// Whether the endpoint answered.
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
        /// Model names.
        /// Limits: at most 1000 items of 1 to 256 characters.
        /// </summary>
        public List<string> Models
        {
            get { return _Models; }
            set { _Models = RunnerGuard.Names(value, 1000, 256); }
        }

        /// <summary>
        /// Whether the endpoint has more models than fit.
        /// Default false.
        /// </summary>
        public bool Truncated { get; set; } = false;

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(CorrelationId, "correlationId");
        }
    }
}

namespace Waffle.Runner.Protocol
{
    using System.Collections.Generic;

    /// <summary>
    /// Answers packValidate with the same correlationId. Sent by the runner.
    /// </summary>
    public class RunnerPackValidateResult : RunnerMessage
    {
        private string? _Code = null;
        private string? _Reason = null;
        private string? _Remedy = null;
        private int _Tasks = 0;
        private List<string> _Problems = new List<string>();

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.PackValidateResult; }
        }

        /// <summary>
        /// Whether the pack is valid.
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
        /// Tasks in the pack.
        /// Limits: 0 or more; a negative value becomes 0.
        /// Default 0.
        /// </summary>
        public int Tasks
        {
            get { return _Tasks; }
            set { _Tasks = RunnerGuard.Count(value); }
        }

        /// <summary>
        /// Problems found.
        /// Limits: at most 200 items of 1 to 1024 characters.
        /// </summary>
        public List<string> Problems
        {
            get { return _Problems; }
            set { _Problems = RunnerGuard.Names(value, 200, 1024); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(CorrelationId, "correlationId");
        }
    }
}

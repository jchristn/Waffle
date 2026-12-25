namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A message could not be handled. The link stays open unless the server closes it. Sent by the runner.
    /// </summary>
    public class RunnerErrorMessage : RunnerMessage
    {
        private string _Code = "";
        private string? _Message = null;
        private string? _RunId = null;

        /// <inheritdoc />
        public override string Type
        {
            get { return RunnerMessageTypes.Error; }
        }

        /// <summary>
        /// Error code.
        /// Limits: 1 to 64 characters.
        /// </summary>
        [JsonRequired]
        public string Code
        {
            get { return _Code; }
            set { _Code = RunnerGuard.Text(value, 64); }
        }

        /// <summary>
        /// Detail for people.
        /// Limits: cut at 1024 characters.
        /// </summary>
        public string? Message
        {
            get { return _Message; }
            set { _Message = RunnerGuard.Clip(value, 1024); }
        }

        /// <summary>
        /// The run, when there is one.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        public string? RunId
        {
            get { return _RunId; }
            set { _RunId = RunnerGuard.OptionalId(value); }
        }

        /// <inheritdoc />
        public override void Validate()
        {
            base.Validate();
            RunnerGuard.Required(Code, "code");
        }
    }
}

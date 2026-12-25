namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// An extra HTTP header for an API endpoint. Give a value or a reference.
    /// </summary>
    public class RunnerHeader : IRunnerValidated
    {
        private string _Name = "";
        private string? _Value = null;
        private string? _ValueRef = null;

        /// <summary>
        /// Header name.
        /// Limits: 1 to 128 characters of an HTTP token.
        /// </summary>
        [JsonRequired]
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.HeaderName(value); }
        }

        /// <summary>
        /// Literal value. Treated as a secret and held in memory only.
        /// Limits: at most 8192 characters, no line breaks.
        /// </summary>
        public string? Value
        {
            get { return _Value; }
            set { _Value = RunnerGuard.HeaderValue(value); }
        }

        /// <summary>
        /// Reference that the runner resolves.
        /// Limits: env:NAME.
        /// </summary>
        public string? ValueRef
        {
            get { return _ValueRef; }
            set { _ValueRef = RunnerGuard.SecretRef(value); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Name, "name");
            if ((Value == null) == (ValueRef == null)) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "A header needs either value or valueRef.");
        }
    }
}

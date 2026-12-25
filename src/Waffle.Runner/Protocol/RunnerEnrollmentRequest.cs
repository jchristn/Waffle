namespace Waffle.Runner.Protocol
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// Body of the enrollment request: exchanges a one-time token for a credential.
    /// </summary>
    public class RunnerEnrollmentRequest : IRunnerValidated
    {
        private string _Token = "";
        private string _Name = "";
        private string _ProtocolVersion = "";
        private string _WaffleVersion = "";
        private string _Platform = "";
        private string _Architecture = "";
        private List<string> _Labels = new List<string>();

        /// <summary>
        /// The one-time token.
        /// Limits: 1 to 512 characters.
        /// </summary>
        [JsonRequired]
        public string Token
        {
            get { return _Token; }
            set { _Token = RunnerGuard.Text(value, 512); }
        }

        /// <summary>
        /// Name shown to people.
        /// Limits: 1 to 128 characters.
        /// </summary>
        [JsonRequired]
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Text(value, 128); }
        }

        /// <summary>
        /// Protocol version, major.minor.
        /// Limits: 1 to 16 characters.
        /// </summary>
        [JsonRequired]
        public string ProtocolVersion
        {
            get { return _ProtocolVersion; }
            set { _ProtocolVersion = RunnerGuard.Text(value, 16); }
        }

        /// <summary>
        /// Waffle version of the runner.
        /// Limits: 1 to 64 characters.
        /// </summary>
        [JsonRequired]
        public string WaffleVersion
        {
            get { return _WaffleVersion; }
            set { _WaffleVersion = RunnerGuard.Text(value, 64); }
        }

        /// <summary>
        /// Operating system.
        /// Limits: 1 to 256 characters.
        /// </summary>
        [JsonRequired]
        public string Platform
        {
            get { return _Platform; }
            set { _Platform = RunnerGuard.Text(value, 256); }
        }

        /// <summary>
        /// Processor architecture.
        /// Limits: 1 to 32 characters.
        /// </summary>
        [JsonRequired]
        public string Architecture
        {
            get { return _Architecture; }
            set { _Architecture = RunnerGuard.Text(value, 32); }
        }

        /// <summary>
        /// Labels of the runner.
        /// Limits: at most 64 items of 1 to 64 characters.
        /// </summary>
        public List<string> Labels
        {
            get { return _Labels; }
            set { _Labels = RunnerGuard.Names(value, 64, 64); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Token, "token");
            RunnerGuard.Required(Name, "name");
            RunnerGuard.Required(ProtocolVersion, "protocolVersion");
            RunnerGuard.Required(WaffleVersion, "waffleVersion");
            RunnerGuard.Required(Platform, "platform");
            RunnerGuard.Required(Architecture, "architecture");
        }
    }
}

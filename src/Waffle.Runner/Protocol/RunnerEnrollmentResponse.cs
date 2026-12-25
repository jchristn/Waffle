namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Answer to an enrollment request.
    /// </summary>
    public class RunnerEnrollmentResponse : IRunnerValidated
    {
        private string _RunnerId = "";
        private string? _Name = null;
        private string _Credential = "";

        /// <summary>
        /// Id of the new runner.
        /// Limits: 1 to 64 letters, digits, _, -.
        /// </summary>
        [JsonRequired]
        public string RunnerId
        {
            get { return _RunnerId; }
            set { _RunnerId = RunnerGuard.Id(value); }
        }

        /// <summary>
        /// Name the server stored.
        /// Limits: at most 128 characters.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.OptionalText(value, 128); }
        }

        /// <summary>
        /// The secret for the link. The server shows it once.
        /// Limits: 16 to 4096 printable ASCII characters, no spaces.
        /// </summary>
        [JsonRequired]
        public string Credential
        {
            get { return _Credential; }
            set { _Credential = RunnerGuard.Credential(value); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(RunnerId, "runnerId");
            RunnerGuard.Required(Credential, "credential");
        }
    }
}

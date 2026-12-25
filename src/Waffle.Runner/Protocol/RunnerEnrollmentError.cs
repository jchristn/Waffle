namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Answer to an enrollment request that failed.
    /// </summary>
    public class RunnerEnrollmentError : IRunnerValidated
    {
        private string _Code = "";
        private string? _Message = null;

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

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Code, "code");
        }
    }
}

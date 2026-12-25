namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A task pack, named by its content.
    /// </summary>
    public class RunnerPackRef : IRunnerValidated
    {
        private string _Name = "";
        private string _Sha256 = "";

        /// <summary>
        /// Name shown to people.
        /// Limits: 1 to 128 characters.
        /// </summary>
        [JsonRequired]
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Name(value, 128); }
        }

        /// <summary>
        /// SHA-256 of the pack content, as waffle runner allow pack prints it.
        /// Limits: 64 lowercase hexadecimal digits.
        /// </summary>
        [JsonRequired]
        public string Sha256
        {
            get { return _Sha256; }
            set { _Sha256 = RunnerGuard.Sha256(value); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Name, "name");
            RunnerGuard.Required(Sha256, "sha256");
        }
    }
}

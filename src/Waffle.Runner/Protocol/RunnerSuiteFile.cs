namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// A suite file sent with a run.
    /// </summary>
    public class RunnerSuiteFile : IRunnerValidated
    {
        private string _Name = "";
        private string _Content = "";

        /// <summary>
        /// File name, for messages.
        /// Limits: 1 to 256 characters.
        /// </summary>
        [JsonRequired]
        public string Name
        {
            get { return _Name; }
            set { _Name = RunnerGuard.Text(value, 256); }
        }

        /// <summary>
        /// The suite file (JSON text).
        /// Limits: 1 to 1048576 characters.
        /// </summary>
        [JsonRequired]
        public string Content
        {
            get { return _Content; }
            set { _Content = RunnerGuard.Text(value, 1048576); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            RunnerGuard.Required(Name, "name");
            RunnerGuard.Required(Content, "content");
        }
    }
}

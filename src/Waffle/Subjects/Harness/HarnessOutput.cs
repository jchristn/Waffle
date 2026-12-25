namespace Waffle.Subjects.Harness
{
    using Waffle.Subjects;

    /// <summary>
    /// What an adapter read from a harness's output.
    /// </summary>
    public class HarnessOutput
    {
        private string _FinalMessage = "";

        /// <summary>
        /// The agent's final message. Never null.
        /// </summary>
        public string FinalMessage
        {
            get { return _FinalMessage; }
            set { _FinalMessage = value ?? ""; }
        }

        /// <summary>
        /// Token usage, or null when the harness does not report it.
        /// </summary>
        public TokenUsage? Usage { get; set; } = null;

        /// <summary>
        /// Model reported by the harness, or null.
        /// </summary>
        public string? ServedModel { get; set; } = null;
    }
}

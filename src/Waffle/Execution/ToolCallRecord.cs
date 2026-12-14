namespace Waffle.Execution
{
    /// <summary>
    /// One tool call in an episode and the result it got.
    /// </summary>
    public class ToolCallRecord
    {
        /// <summary>
        /// Zero-based user turn index.
        /// </summary>
        public int Turn { get; set; } = 0;

        /// <summary>
        /// Zero-based index of the assistant message that issued the call, within the turn.
        /// </summary>
        public int Step { get; set; } = 0;

        /// <summary>
        /// Tool name.
        /// </summary>
        public string Name { get; set; } = "";

        /// <summary>
        /// Arguments JSON as sent by the model.
        /// </summary>
        public string ArgumentsJson { get; set; } = "{}";

        /// <summary>
        /// Result text returned to the model.
        /// </summary>
        public string Result { get; set; } = "";

        /// <summary>
        /// True when the result was an error.
        /// </summary>
        public bool IsError { get; set; } = false;

        /// <summary>
        /// True when the call named an unknown tool or had arguments that are not a JSON object.
        /// </summary>
        public bool Malformed { get; set; } = false;

        /// <summary>
        /// Exit code for command-like tools.
        /// </summary>
        public int? ExitCode { get; set; }
    }
}

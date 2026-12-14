namespace Waffle.Cases
{
    /// <summary>
    /// A fixed result returned when the model calls a tool. Scripted results for the same tool are returned in order; the last one repeats.
    /// </summary>
    public class ScriptedToolResult
    {
        /// <summary>
        /// Tool name.
        /// </summary>
        public string Tool { get; set; } = "";

        /// <summary>
        /// When set, this result applies only when the raw arguments JSON contains this text (case-insensitive).
        /// </summary>
        public string? WhenArgumentContains { get; set; }

        /// <summary>
        /// Result text returned to the model.
        /// </summary>
        public string Result { get; set; } = "";

        /// <summary>
        /// True when the result is an error (for example a failed test run or a validation error).
        /// </summary>
        public bool IsError { get; set; } = false;

        /// <summary>
        /// Exit code reported with the result, when the tool is a command.
        /// </summary>
        public int? ExitCode { get; set; }
    }
}

namespace Waffle.Subjects.ToolLoop
{
    /// <summary>
    /// The result of executing one simulated tool call.
    /// </summary>
    public class ToolExecutionResult
    {
        private string _Result = "";

        /// <summary>
        /// Result text returned to the model. Never null.
        /// </summary>
        public string Result
        {
            get { return _Result; }
            set { _Result = value ?? ""; }
        }

        /// <summary>
        /// True when the result is an error.
        /// </summary>
        public bool IsError { get; set; } = false;

        /// <summary>
        /// True when the call named an unknown tool or had arguments that are not a JSON object.
        /// </summary>
        public bool Malformed { get; set; } = false;

        /// <summary>
        /// Exit code for command-like tools, or null.
        /// Any value is valid.
        /// </summary>
        public int? ExitCode { get; set; } = null;
    }
}

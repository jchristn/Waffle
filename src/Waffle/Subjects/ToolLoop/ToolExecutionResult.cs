namespace Waffle.Subjects.ToolLoop
{
    /// <summary>
    /// The result of executing one simulated tool call.
    /// </summary>
    public class ToolExecutionResult
    {
        private string _Result = "";
        private double? _ArgumentParseMs = null;

        /// <summary>
        /// Result text returned to the model. Never null.
        /// </summary>
        public string Result
        {
            get { return _Result; }
            set { _Result = value ?? ""; }
        }

        /// <summary>
        /// Time taken to read the arguments in milliseconds, or null when they were not read. Minimum 0. Lower values are
        /// raised.
        /// </summary>
        public double? ArgumentParseMs
        {
            get { return _ArgumentParseMs; }
            set { _ArgumentParseMs = Guard.AtLeastZero(value); }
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

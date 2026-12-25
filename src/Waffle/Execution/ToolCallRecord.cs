namespace Waffle.Execution
{
    /// <summary>
    /// One tool call in an episode and the result it got.
    /// </summary>
    public class ToolCallRecord
    {
        private int _Turn = 0;
        private int _Step = 0;
        private string _Name = "";
        private string _ArgumentsJson = "{}";
        private string _Result = "";

        /// <summary>
        /// Zero-based user turn index.
        /// </summary>
        public int Turn
        {
            get { return _Turn; }
            set { _Turn = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Zero-based index of the assistant message that issued the call, within the turn.
        /// </summary>
        public int Step
        {
            get { return _Step; }
            set { _Step = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool name.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// Arguments JSON as sent by the model.
        /// </summary>
        public string ArgumentsJson
        {
            get { return _ArgumentsJson; }
            set { _ArgumentsJson = value ?? "{}"; }
        }

        /// <summary>
        /// Result text returned to the model.
        /// </summary>
        public string Result
        {
            get { return _Result; }
            set { _Result = value ?? ""; }
        }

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
        /// Any value is valid.
        /// </summary>
        public int? ExitCode { get; set; }
    }
}

namespace Waffle.Server.Core.Authoring
{
    using Waffle.Cases;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// A prepared result of a tool. Several results of a tool are returned in order, and the last one repeats.
    /// </summary>
    public class TestToolResult
    {
        private string _Tool = "";
        private string? _WhenArgumentContains = null;
        private string _Result = "";
        private int? _Times = null;

        /// <summary>
        /// Tool. At most 256 characters.
        /// </summary>
        public string Tool
        {
            get { return _Tool; }
            set { _Tool = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// Return the result only when the arguments contain this text. At most 10,000 characters.
        /// </summary>
        public string? WhenArgumentContains
        {
            get { return _WhenArgumentContains; }
            set { _WhenArgumentContains = TestLimits.Value(value); }
        }

        /// <summary>
        /// Text the model gets. At most 1,000,000 characters.
        /// </summary>
        public string Result
        {
            get { return _Result; }
            set { _Result = TestLimits.Text(value) ?? ""; }
        }

        /// <summary>
        /// Whether the result is a failure, such as a failed test run.
        /// </summary>
        public bool IsError { get; set; } = false;

        /// <summary>
        /// Exit code. Any value is valid.
        /// </summary>
        public int? ExitCode { get; set; }

        /// <summary>
        /// How many calls get this result, 1 to 1,000. Null for one, or for every further call when it is the last. After the last result
        /// with a limit the tool works as without prepared results.
        /// </summary>
        /// <exception cref="Waffle.Server.Core.Errors.FieldException">Out of range.</exception>
        public int? Times
        {
            get { return _Times; }
            set { _Times = value == null || value >= 1 && value <= ScriptedToolResult.MaxTimes ? value : throw new FieldException("times", "outOfRange", "A result is given 1 to " + ScriptedToolResult.MaxTimes + " times."); }
        }

        /// <summary>
        /// Whether the call also does its work, although the model gets this result. For a timeout after the work was done.
        /// </summary>
        public bool Acts { get; set; } = false;
    }
}

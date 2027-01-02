namespace Waffle.Cases
{
    using System;

    /// <summary>
    /// A fixed result returned when the model calls a tool. Scripted results for the same tool are returned in order; the last one repeats, unless Times limits it.
    /// </summary>
    public class ScriptedToolResult
    {
        private string _Tool = "";
        private string _Result = "";
        private int? _Times = null;

        /// <summary>
        /// Largest value of Times.
        /// </summary>
        public const int MaxTimes = 1000;

        /// <summary>
        /// Tool name.
        /// </summary>
        public string Tool
        {
            get { return _Tool; }
            set { _Tool = value ?? ""; }
        }

        /// <summary>
        /// When set, this result applies only when the raw arguments JSON contains this text (case-insensitive). A sign that the
        /// model wrote as a \u escape is found too.
        /// </summary>
        public string? WhenArgumentContains { get; set; }

        /// <summary>
        /// Result text returned to the model.
        /// </summary>
        public string Result
        {
            get { return _Result; }
            set { _Result = value ?? ""; }
        }

        /// <summary>
        /// True when the result is an error (for example a failed test run or a validation error).
        /// </summary>
        public bool IsError { get; set; } = false;

        /// <summary>
        /// Exit code reported with the result, when the tool is a command.
        /// Any value is valid.
        /// </summary>
        public int? ExitCode { get; set; }

        /// <summary>
        /// How many calls get this result before the next one comes, 1 to <see cref="MaxTimes"/>. After the last result with a limit, the
        /// action or the standard behavior of the tool answers. Null (default): one call, or every further call for the last result.
        /// <para>Example, a lookup that fails twice and then works: a result with IsError and Times 2, and a Read action for the same tool.</para>
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Out of range.</exception>
        public int? Times
        {
            get { return _Times; }
            set { _Times = Guard.Range(value, 1, MaxTimes); }
        }

        /// <summary>
        /// True when the call also does what the action or the standard behavior of the tool does, although the model gets this result. For
        /// a timeout after the work was done. A call that the action refuses gets the error of the action. Default false.
        /// </summary>
        public bool Acts { get; set; } = false;
    }
}

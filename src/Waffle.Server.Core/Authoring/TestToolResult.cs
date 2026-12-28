namespace Waffle.Server.Core.Authoring
{
    /// <summary>
    /// A prepared result of a tool. Several results of a tool are returned in order, and the last one repeats.
    /// </summary>
    public class TestToolResult
    {
        private string _Tool = "";
        private string? _WhenArgumentContains = null;
        private string _Result = "";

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
    }
}

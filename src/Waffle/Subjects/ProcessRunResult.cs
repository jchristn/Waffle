namespace Waffle.Subjects
{
    /// <summary>
    /// The outcome of running an external process for a command or harness subject.
    /// </summary>
    public class ProcessRunResult
    {
        private string _StandardOutput = "";
        private string _StandardError = "";

        /// <summary>
        /// Exit code, or -1 when the process timed out and was killed.
        /// Any value is valid.
        /// </summary>
        public int ExitCode { get; set; } = 0;

        /// <summary>
        /// Captured standard output. Never null.
        /// </summary>
        public string StandardOutput
        {
            get { return _StandardOutput; }
            set { _StandardOutput = value ?? ""; }
        }

        /// <summary>
        /// Captured standard error. Never null.
        /// </summary>
        public string StandardError
        {
            get { return _StandardError; }
            set { _StandardError = value ?? ""; }
        }

        /// <summary>
        /// True when the process exceeded its timeout and was killed with its process tree.
        /// </summary>
        public bool TimedOut { get; set; } = false;
    }
}

namespace Waffle.Workspaces
{
    /// <summary>
    /// What happened when a command ran.
    /// </summary>
    public class WorkspaceCommandResult
    {
        private string _StandardOutput = "";
        private string _StandardError = "";
        private long _DurationMs = 0;

        /// <summary>
        /// False when the program was not found or could not be started. StandardError then says why.
        /// </summary>
        public bool Started { get; set; } = true;

        /// <summary>
        /// Exit code, or -1 when the command did not start or ran out of time. Any value is valid.
        /// </summary>
        public int ExitCode { get; set; } = 0;

        /// <summary>
        /// True when the command ran out of time and was stopped with its process tree.
        /// </summary>
        public bool TimedOut { get; set; } = false;

        /// <summary>
        /// The end of standard output. Never null.
        /// </summary>
        public string StandardOutput
        {
            get { return _StandardOutput; }
            set { _StandardOutput = value ?? ""; }
        }

        /// <summary>
        /// The end of standard error. Never null.
        /// </summary>
        public string StandardError
        {
            get { return _StandardError; }
            set { _StandardError = value ?? ""; }
        }

        /// <summary>
        /// True when either stream was longer than the limit and its beginning was dropped.
        /// </summary>
        public bool OutputTruncated { get; set; } = false;

        /// <summary>
        /// Milliseconds from start to end. Negative values become 0.
        /// </summary>
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when the command started, finished in time and exited with 0.
        /// </summary>
        public bool Success
        {
            get { return Started && !TimedOut && ExitCode == 0; }
        }
    }
}

namespace Waffle.Subjects
{
    /// <summary>
    /// The outcome of running an external process for a command or harness subject.
    /// </summary>
    public class ProcessRunResult
    {
        /// <summary>
        /// Exit code, or -1 when the process timed out and was killed.
        /// </summary>
        public int ExitCode { get; set; } = 0;

        /// <summary>
        /// Captured standard output. Never null.
        /// </summary>
        public string StandardOutput { get; set; } = "";

        /// <summary>
        /// Captured standard error. Never null.
        /// </summary>
        public string StandardError { get; set; } = "";

        /// <summary>
        /// True when the process exceeded its timeout and was killed with its process tree.
        /// </summary>
        public bool TimedOut { get; set; } = false;
    }
}

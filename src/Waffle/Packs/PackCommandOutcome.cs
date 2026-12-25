namespace Waffle.Packs
{
    /// <summary>
    /// What one command of a pack did.
    /// </summary>
    public class PackCommandOutcome
    {
        private string _Command = "";
        private string _Output = "";
        private long _DurationMs = 0;

        /// <summary>
        /// The command as text. Never null.
        /// </summary>
        public string Command
        {
            get { return _Command; }
            set { _Command = value ?? ""; }
        }

        /// <summary>
        /// Exit code that means success. Any value is valid.
        /// </summary>
        public int ExpectedExitCode { get; set; }

        /// <summary>
        /// Exit code, or -1 when it did not start or ran out of time. Any value is valid.
        /// </summary>
        public int ExitCode { get; set; }

        /// <summary>
        /// False when the program could not be started.
        /// </summary>
        public bool Started { get; set; }

        /// <summary>
        /// True when it ran out of time.
        /// </summary>
        public bool TimedOut { get; set; }

        /// <summary>
        /// True when it exited in time with the expected code.
        /// </summary>
        public bool Passed { get; set; }

        /// <summary>
        /// The end of its output. Never null.
        /// </summary>
        public string Output
        {
            get { return _Output; }
            set { _Output = value ?? ""; }
        }

        /// <summary>
        /// Milliseconds it ran. Negative values become 0.
        /// </summary>
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }
    }
}

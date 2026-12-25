namespace Waffle.Workspaces
{
    using System.Collections.Generic;
    using Waffle.Telemetry;

    /// <summary>
    /// What happened when a command ran.
    /// </summary>
    public class WorkspaceCommandResult
    {
        private string _StandardOutput = "";
        private string _StandardError = "";
        private long _DurationMs = 0;
        private double? _CpuMs = null;
        private long? _PeakMemoryBytes = null;
        private long? _StandardOutputBytes = null;
        private long? _StandardErrorBytes = null;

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
        /// Processor time of the command in milliseconds, up to the last reading before it ended. Null, the default, when it was not measured. Minimum 0. Lower values are raised.
        /// </summary>
        public double? CpuMs
        {
            get { return _CpuMs; }
            set { _CpuMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Most memory the command held at a reading, in bytes. Null, the default, when it was not measured. Minimum 0. Lower values are raised.
        /// </summary>
        public long? PeakMemoryBytes
        {
            get { return _PeakMemoryBytes; }
            set { _PeakMemoryBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Bytes written to standard output, including those not kept. Null, the default, when it was not measured. Minimum 0. Lower values are raised.
        /// </summary>
        public long? StandardOutputBytes
        {
            get { return _StandardOutputBytes; }
            set { _StandardOutputBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Bytes written to standard error, including those not kept. Null, the default, when it was not measured. Minimum 0. Lower values are raised.
        /// </summary>
        public long? StandardErrorBytes
        {
            get { return _StandardErrorBytes; }
            set { _StandardErrorBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the start of standard output was dropped, or null, the default, when only OutputTruncated is known.
        /// </summary>
        public bool? StandardOutputTruncated { get; set; }

        /// <summary>
        /// Whether the start of standard error was dropped, or null, the default, when only OutputTruncated is known.
        /// </summary>
        public bool? StandardErrorTruncated { get; set; }

        /// <summary>
        /// When output arrived on each stream, or null, the default, when it was not measured.
        /// </summary>
        public List<OutputPart>? Output { get; set; }

        /// <summary>
        /// True when the command started, finished in time and exited with 0.
        /// </summary>
        public bool Success
        {
            get { return Started && !TimedOut && ExitCode == 0; }
        }
    }
}

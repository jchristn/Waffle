namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One command run in a workspace.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class WorkspaceCommandTelemetry : TelemetryRecord
    {
        private double? _CpuMs = null;
        private long? _PeakMemoryBytes = null;
        private long? _TimeoutSeconds = null;
        private long? _StdoutBytes = null;
        private long? _StderrBytes = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.WorkspaceCommand; }
        }

        /// <summary>
        /// Executable.
        /// </summary>
        public string? Executable { get; set; }

        /// <summary>
        /// Arguments.
        /// </summary>
        public List<string>? Arguments { get; set; }

        /// <summary>
        /// Working folder.
        /// </summary>
        public string? WorkingDirectory { get; set; }

        /// <summary>
        /// Names of the environment variables that were set. Values are never recorded.
        /// </summary>
        public List<string>? EnvironmentNames { get; set; }

        /// <summary>
        /// Exit code.
        /// Any value is valid.
        /// </summary>
        public long? ExitCode { get; set; }

        /// <summary>
        /// Processor time used, sampled while the command runs.
        /// Minimum 0.
        /// </summary>
        public double? CpuMs
        {
            get { return _CpuMs; }
            set { _CpuMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Most memory used, sampled while the command runs.
        /// Minimum 0.
        /// </summary>
        public long? PeakMemoryBytes
        {
            get { return _PeakMemoryBytes; }
            set { _PeakMemoryBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time limit.
        /// Minimum 0.
        /// </summary>
        public long? TimeoutSeconds
        {
            get { return _TimeoutSeconds; }
            set { _TimeoutSeconds = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether the time limit stopped the command.
        /// </summary>
        public bool? TimedOut { get; set; }

        /// <summary>
        /// Size of standard output.
        /// Minimum 0.
        /// </summary>
        public long? StdoutBytes
        {
            get { return _StdoutBytes; }
            set { _StdoutBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of standard error.
        /// Minimum 0.
        /// </summary>
        public long? StderrBytes
        {
            get { return _StderrBytes; }
            set { _StderrBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether standard output was cut.
        /// </summary>
        public bool? StdoutTruncated { get; set; }

        /// <summary>
        /// Whether standard error was cut.
        /// </summary>
        public bool? StderrTruncated { get; set; }

        /// <summary>
        /// Time, stream and size of each piece of output.
        /// </summary>
        public List<OutputPart>? Output { get; set; }

        /// <summary>
        /// Standard output.
        /// </summary>
        public string? Stdout { get; set; }

        /// <summary>
        /// Standard error.
        /// </summary>
        public string? Stderr { get; set; }
    }
}

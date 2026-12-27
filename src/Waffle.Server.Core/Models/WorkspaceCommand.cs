namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One command run in a workspace.
    /// </summary>
    public class WorkspaceCommand : IEntity, IContentRecord
    {
        private string _Id = Ids.New(Ids.WorkspaceCommand);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _Executable = "";
        private List<string> _Arguments = new List<string>();
        private List<string> _EnvironmentNames = new List<string>();
        private double? _StartOffsetMs = null;
        private double? _DurationMs = null;
        private double? _CpuMs = null;
        private long? _PeakMemoryBytes = null;
        private long _StdoutBytes = 0;
        private long _StderrBytes = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>wcm_</c>.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = Require.NotBlank(value); }
        }

        /// <summary>
        /// Tenant.
        /// </summary>
        public string TenantId
        {
            get { return _TenantId; }
            set { _TenantId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Run.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Trial.
        /// </summary>
        public string? TrialId { get; set; }

        /// <summary>
        /// Order within the trial.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Executable.
        /// </summary>
        public string Executable
        {
            get { return _Executable; }
            set { _Executable = value ?? ""; }
        }

        /// <summary>
        /// Arguments.
        /// </summary>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = Require.NoNulls(value); }
        }

        /// <summary>
        /// Working directory, on the machine that ran the command.
        /// </summary>
        public string? WorkingDirectory { get; set; }

        /// <summary>
        /// Names of environment variables that were set.
        /// </summary>
        public List<string> EnvironmentNames
        {
            get { return _EnvironmentNames; }
            set { _EnvironmentNames = Require.NoNulls(value); }
        }

        /// <summary>
        /// Exit code. Any value is valid.
        /// </summary>
        public int? ExitCode { get; set; }

        /// <summary>
        /// Milliseconds from the start of the run.
        /// </summary>
        public double? StartOffsetMs
        {
            get { return _StartOffsetMs; }
            set { _StartOffsetMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Duration.
        /// </summary>
        public double? DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Processor time.
        /// </summary>
        public double? CpuMs
        {
            get { return _CpuMs; }
            set { _CpuMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Peak memory.
        /// </summary>
        public long? PeakMemoryBytes
        {
            get { return _PeakMemoryBytes; }
            set { _PeakMemoryBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether it was stopped by its time limit.
        /// </summary>
        public bool TimedOut { get; set; } = false;

        /// <summary>
        /// Whether its output was cut.
        /// </summary>
        public bool Truncated { get; set; } = false;

        /// <summary>
        /// Size of standard output.
        /// </summary>
        public long StdoutBytes
        {
            get { return _StdoutBytes; }
            set { _StdoutBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Size of standard error.
        /// </summary>
        public long StderrBytes
        {
            get { return _StderrBytes; }
            set { _StderrBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Standard output.
        /// </summary>
        public string? StdoutPayloadId { get; set; }

        /// <summary>
        /// Standard error.
        /// </summary>
        public string? StderrPayloadId { get; set; }

        /// <summary>
        /// When the record was created.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }

        /// <inheritdoc />
        public bool ContentWithheld { get; set; } = false;

        /// <inheritdoc />
        public void WithholdContent()
        {
            ContentWithheld = Arguments.Count > 0;
            Arguments = new List<string>();
        }
    }
}

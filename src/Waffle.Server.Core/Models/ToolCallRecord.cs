namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One tool call.
    /// </summary>
    public class ToolCallRecord : IEntity, IContentRecord
    {
        private string _Id = Ids.New(Ids.ToolCallRecord);
        private string _TenantId = "";
        private string _RunId = "";
        private string _TrialId = "";
        private int _TurnIndex = 0;
        private int _Step = 0;
        private int _Position = 0;
        private string _Name = "";
        private long _ResultBytes = 0;
        private double? _StartOffsetMs = null;
        private double? _DurationMs = null;
        private int _RepeatedCount = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>tcl_</c>.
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
        public string TrialId
        {
            get { return _TrialId; }
            set { _TrialId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Session.
        /// </summary>
        public string? SessionId { get; set; }

        /// <summary>
        /// Turn within the session, from 0.
        /// </summary>
        public int TurnIndex
        {
            get { return _TurnIndex; }
            set { _TurnIndex = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Step within the turn.
        /// </summary>
        public int Step
        {
            get { return _Step; }
            set { _Step = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Order within the trial.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool.
        /// </summary>
        public string Name
        {
            get { return _Name; }
            set { _Name = value ?? ""; }
        }

        /// <summary>
        /// First 500 characters of the arguments.
        /// </summary>
        public string? ArgumentsPreview { get; set; }

        /// <summary>
        /// First 500 characters of the result.
        /// </summary>
        public string? ResultPreview { get; set; }

        /// <summary>
        /// Arguments.
        /// </summary>
        public string? ArgumentsPayloadId { get; set; }

        /// <summary>
        /// Result.
        /// </summary>
        public string? ResultPayloadId { get; set; }

        /// <summary>
        /// Size of the result.
        /// </summary>
        public long ResultBytes
        {
            get { return _ResultBytes; }
            set { _ResultBytes = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether it failed.
        /// </summary>
        public bool IsError { get; set; } = false;

        /// <summary>
        /// Whether its arguments could not be read.
        /// </summary>
        public bool Malformed { get; set; } = false;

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
        /// Earlier identical calls in the trial.
        /// </summary>
        public int RepeatedCount
        {
            get { return _RepeatedCount; }
            set { _RepeatedCount = Require.AtLeastZero(value); }
        }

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
            ContentWithheld = !String.IsNullOrEmpty(ArgumentsPreview) || !String.IsNullOrEmpty(ResultPreview);
            ArgumentsPreview = null;
            ResultPreview = null;
        }
    }
}

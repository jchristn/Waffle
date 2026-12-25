namespace Waffle.Server.Core.Models
{
    using System;

    /// <summary>
    /// One attempt at a case.
    /// </summary>
    public class Trial : IEntity, IContentRecord
    {
        private string _Id = Ids.New(Ids.Trial);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _CaseId = "";
        private string _CaseKey = "";
        private string _Template = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private int _TrialNumber = 0;
        private string _Status = "";
        private double _Score = 0;
        private DateTime? _StartedUtc = null;
        private double? _StartOffsetMs = null;
        private long _DurationMs = 0;
        private double? _QueueMs = null;
        private double? _ModelMs = null;
        private double? _ToolMs = null;
        private double? _GradingMs = null;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private long? _CachedInputTokens = null;
        private long? _CacheWriteTokens = null;
        private long? _ReasoningTokens = null;
        private int _Requests = 0;
        private int _Retries = 0;
        private int _ChecksTotal = 0;
        private int _ChecksPassed = 0;
        private DateTime _CreatedUtc = Require.Now();

        /// <summary>
        /// Record id with the prefix <c>trl_</c>.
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
        /// Order in the report.
        /// </summary>
        public int Position
        {
            get { return _Position; }
            set { _Position = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Case record.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = Require.NotBlank(value); }
        }

        /// <summary>
        /// Case id inside the run.
        /// </summary>
        public string CaseKey
        {
            get { return _CaseKey; }
            set { _CaseKey = value ?? ""; }
        }

        /// <summary>
        /// Template id.
        /// </summary>
        public string Template
        {
            get { return _Template; }
            set { _Template = value ?? ""; }
        }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// Trial number, from 1.
        /// </summary>
        public int TrialNumber
        {
            get { return _TrialNumber; }
            set { _TrialNumber = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// <c>graded</c>, <c>error</c>, <c>notApplicable</c> or <c>notRun</c>.
        /// </summary>
        public string Status
        {
            get { return _Status; }
            set { _Status = value ?? ""; }
        }

        /// <summary>
        /// Score, 0 to 1.
        /// </summary>
        public double Score
        {
            get { return _Score; }
            set { _Score = Require.Fraction(value); }
        }

        /// <summary>
        /// Start.
        /// </summary>
        public DateTime? StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = Require.Utc(value); }
        }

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
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time waiting to start.
        /// </summary>
        public double? QueueMs
        {
            get { return _QueueMs; }
            set { _QueueMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time waiting for the model.
        /// </summary>
        public double? ModelMs
        {
            get { return _ModelMs; }
            set { _ModelMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time in tools.
        /// </summary>
        public double? ToolMs
        {
            get { return _ToolMs; }
            set { _ToolMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time grading.
        /// </summary>
        public double? GradingMs
        {
            get { return _GradingMs; }
            set { _GradingMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens read from a cache.
        /// </summary>
        public long? CachedInputTokens
        {
            get { return _CachedInputTokens; }
            set { _CachedInputTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens written to a cache.
        /// </summary>
        public long? CacheWriteTokens
        {
            get { return _CacheWriteTokens; }
            set { _CacheWriteTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Reasoning tokens.
        /// </summary>
        public long? ReasoningTokens
        {
            get { return _ReasoningTokens; }
            set { _ReasoningTokens = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests.
        /// </summary>
        public int Requests
        {
            get { return _Requests; }
            set { _Requests = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries.
        /// </summary>
        public int Retries
        {
            get { return _Retries; }
            set { _Retries = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Error message.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Kind of error.
        /// </summary>
        public string? ErrorClass { get; set; }

        /// <summary>
        /// Why the trial ended.
        /// </summary>
        public string? StopReason { get; set; }

        /// <summary>
        /// Checks.
        /// </summary>
        public int ChecksTotal
        {
            get { return _ChecksTotal; }
            set { _ChecksTotal = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks passed.
        /// </summary>
        public int ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether its conversation was kept.
        /// </summary>
        public bool HasTranscript { get; set; } = false;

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
            ContentWithheld = !String.IsNullOrEmpty(Error);
            Error = null;
        }
    }
}

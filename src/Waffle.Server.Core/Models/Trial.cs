namespace Waffle.Server.Core.Models
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// One attempt at a case.
    /// </summary>
    public class Trial : IEntity, IContentRecord
    {
        private static readonly string[] _Times = new string[] { "totalMs", "queueMs", "setupMs", "requestWaitMs", "retryWaitMs", "firstOutputWaitMs", "generatingMs", "responseMs", "modelMs", "toolMs", "gradingMs", "cleanupMs", "otherMs" };

        private string _Id = Ids.New(Ids.Trial);
        private string _TenantId = "";
        private string _RunId = "";
        private int _Position = 0;
        private string _CaseId = "";
        private string _CaseKey = "";
        private string? _CaseName = null;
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
        private double? _SetupMs = null;
        private double? _RequestWaitMs = null;
        private double? _RetryWaitMs = null;
        private double? _FirstOutputWaitMs = null;
        private double? _GeneratingMs = null;
        private double? _ResponseMs = null;
        private double? _CleanupMs = null;
        private double? _OtherMs = null;
        private double? _TotalMs = null;
        private Dictionary<string, string> _Missing = new Dictionary<string, string>();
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
        /// Name that a person gave the case, or null. At most 200 characters.
        /// </summary>
        public string? CaseName
        {
            get { return _CaseName; }
            set { _CaseName = Require.MaxLength(value, Waffle.Suites.TemplateCase.MaxNameLength); }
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
        /// Duration of the conversation with the model, as the report states it: waits before and between requests included, the queue and grading left out.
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
        /// Time the model took to respond. Waits inside Waffle are left out; requestWaitMs and retryWaitMs have them.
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
        /// Time preparing.
        /// </summary>
        public double? SetupMs
        {
            get { return _SetupMs; }
            set { _SetupMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time requests were held back inside Waffle: for the request rate, for a place among all requests, or for room in a budget.
        /// </summary>
        public double? RequestWaitMs
        {
            get { return _RequestWaitMs; }
            set { _RequestWaitMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Pauses between a failed attempt and the next one.
        /// </summary>
        public double? RetryWaitMs
        {
            get { return _RetryWaitMs; }
            set { _RetryWaitMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time to the first output, added up over the responses that show it. Part of modelMs.
        /// </summary>
        public double? FirstOutputWaitMs
        {
            get { return _FirstOutputWaitMs; }
            set { _FirstOutputWaitMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time from the first output to the end of the same responses. Part of modelMs.
        /// </summary>
        public double? GeneratingMs
        {
            get { return _GeneratingMs; }
            set { _GeneratingMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time of the responses that cannot be divided: not streamed, failed before any output, or from a harness. Part of modelMs.
        /// </summary>
        public double? ResponseMs
        {
            get { return _ResponseMs; }
            set { _ResponseMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Time cleaning up.
        /// </summary>
        public double? CleanupMs
        {
            get { return _CleanupMs; }
            set { _CleanupMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The rest of totalMs.
        /// </summary>
        public double? OtherMs
        {
            get { return _OtherMs; }
            set { _OtherMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// The whole time of the trial, from waiting for its turn to the end. It is the sum of queueMs, setupMs, requestWaitMs, retryWaitMs, modelMs, toolMs, gradingMs, cleanupMs and otherMs.
        /// </summary>
        public double? TotalMs
        {
            get { return _TotalMs; }
            set { _TotalMs = Require.AtLeastZero(value); }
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

        /// <summary>
        /// Field to the reason why it has no value, one of <c>missingReason</c> in the code lists.
        /// </summary>
        public Dictionary<string, string> Missing
        {
            get { return _Missing; }
            set { _Missing = Require.NoNulls(value); }
        }

        /// <inheritdoc />
        public bool ContentWithheld { get; set; } = false;

        /// <inheritdoc />
        public void WithholdContent()
        {
            ContentWithheld = !String.IsNullOrEmpty(Error);
            Error = null;
        }

        /// <summary>
        /// The reasons that concern the times of a trial.
        /// </summary>
        internal static Dictionary<string, string> TimesOf(IReadOnlyDictionary<string, string> missing)
        {
            Require.NotNull(missing, nameof(missing));
            Dictionary<string, string> ret = new Dictionary<string, string>();
            foreach (string name in _Times)
                if (missing.TryGetValue(name == "totalMs" ? "durationMs" : name, out string? reason)) ret[name] = reason;
            return ret;
        }

        /// <summary>
        /// The reasons of a trial that is known from its report only, which has no more than the duration.
        /// </summary>
        internal static Dictionary<string, string> TimesNotRecorded()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            foreach (string name in _Times) ret[name] = "notRecorded";
            return ret;
        }
    }
}

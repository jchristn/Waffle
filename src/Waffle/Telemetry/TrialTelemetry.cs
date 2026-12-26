namespace Waffle.Telemetry
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// One attempt at a case.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class TrialTelemetry : TelemetryUsage
    {
        private double? _QueueMs = null;
        private double? _SetupMs = null;
        private double? _ModelMs = null;
        private double? _ToolMs = null;
        private double? _WorkspaceMs = null;
        private double? _GradingMs = null;
        private double? _CleanupMs = null;
        private double? _RequestWaitMs = null;
        private double? _RetryWaitMs = null;
        private double? _FirstOutputWaitMs = null;
        private double? _GeneratingMs = null;
        private double? _ResponseMs = null;
        private double? _OtherMs = null;
        private long? _Turns = null;
        private long? _Requests = null;
        private long? _Attempts = null;
        private long? _Retries = null;
        private long? _ToolCalls = null;
        private long? _ChecksPassed = null;
        private long? _ChecksFailed = null;
        private long? _ChecksNotGraded = null;
        private double? _Score = null;
        private long? _ContextStartTokens = null;
        private long? _ContextEndTokens = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Trial; }
        }

        /// <summary>
        /// Time spent waiting for a place.
        /// Minimum 0.
        /// </summary>
        public double? QueueMs
        {
            get { return _QueueMs; }
            set { _QueueMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent preparing.
        /// Minimum 0.
        /// </summary>
        public double? SetupMs
        {
            get { return _SetupMs; }
            set { _SetupMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time the subject took to respond, failed attempts included. Waits inside Waffle are left out; requestWaitMs and retryWaitMs have them.
        /// Minimum 0.
        /// </summary>
        public double? ModelMs
        {
            get { return _ModelMs; }
            set { _ModelMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent in tool calls.
        /// Minimum 0.
        /// </summary>
        public double? ToolMs
        {
            get { return _ToolMs; }
            set { _ToolMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent in workspace commands. They run during other parts, so this is not added to them.
        /// Minimum 0.
        /// </summary>
        public double? WorkspaceMs
        {
            get { return _WorkspaceMs; }
            set { _WorkspaceMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent grading, the judge included.
        /// Minimum 0.
        /// </summary>
        public double? GradingMs
        {
            get { return _GradingMs; }
            set { _GradingMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent cleaning up.
        /// Minimum 0.
        /// </summary>
        public double? CleanupMs
        {
            get { return _CleanupMs; }
            set { _CleanupMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time requests were held back inside Waffle before they were sent: for the request rate, for a place among all requests, or for room in a budget.
        /// Minimum 0.
        /// </summary>
        public double? RequestWaitMs
        {
            get { return _RequestWaitMs; }
            set { _RequestWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Pauses between a failed attempt and the next one.
        /// Minimum 0.
        /// </summary>
        public double? RetryWaitMs
        {
            get { return _RetryWaitMs; }
            set { _RetryWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time from sending to the first output, added up over the responses that show it. Part of modelMs.
        /// Minimum 0.
        /// </summary>
        public double? FirstOutputWaitMs
        {
            get { return _FirstOutputWaitMs; }
            set { _FirstOutputWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time from the first output to the end, added up over the same responses. Part of modelMs.
        /// Minimum 0.
        /// </summary>
        public double? GeneratingMs
        {
            get { return _GeneratingMs; }
            set { _GeneratingMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time of the responses that cannot be divided, because they were not streamed, failed before any output, or came from a harness. Part of modelMs.
        /// Minimum 0.
        /// </summary>
        public double? ResponseMs
        {
            get { return _ResponseMs; }
            set { _ResponseMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The rest of durationMs: building requests, writing records and everything else that has no field of its own.
        /// Minimum 0.
        /// </summary>
        public double? OtherMs
        {
            get { return _OtherMs; }
            set { _OtherMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Turns played.
        /// Minimum 0.
        /// </summary>
        public long? Turns
        {
            get { return _Turns; }
            set { _Turns = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Requests to the subject.
        /// Minimum 0.
        /// </summary>
        public long? Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts of those requests, retries included.
        /// Minimum 0.
        /// </summary>
        public long? Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts that were repeated after a failure.
        /// Minimum 0.
        /// </summary>
        public long? Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls.
        /// Minimum 0.
        /// </summary>
        public long? ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks that passed.
        /// Minimum 0.
        /// </summary>
        public long? ChecksPassed
        {
            get { return _ChecksPassed; }
            set { _ChecksPassed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks that failed.
        /// Minimum 0.
        /// </summary>
        public long? ChecksFailed
        {
            get { return _ChecksFailed; }
            set { _ChecksFailed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Checks that could not be graded.
        /// Minimum 0.
        /// </summary>
        public long? ChecksNotGraded
        {
            get { return _ChecksNotGraded; }
            set { _ChecksNotGraded = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Share of required checks that passed.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Outcome as the report states it: Graded, Error, NotApplicable or NotRun. For a pack task: Passed, Failed, CouldNotRun or NotGraded.
        /// </summary>
        public string? Outcome { get; set; }

        /// <summary>
        /// Why the trial ended early.
        /// </summary>
        public string? StopReason { get; set; }

        /// <summary>
        /// Error message.
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Input tokens of the first request.
        /// Minimum 0.
        /// </summary>
        public long? ContextStartTokens
        {
            get { return _ContextStartTokens; }
            set { _ContextStartTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the last request.
        /// Minimum 0.
        /// </summary>
        public long? ContextEndTokens
        {
            get { return _ContextEndTokens; }
            set { _ContextEndTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the last request less those of the first. Negative when the context shrank.
        /// Any value is valid.
        /// </summary>
        public long? ContextGrowthTokens { get; set; }
    }
}

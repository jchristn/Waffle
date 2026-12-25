namespace Waffle.Telemetry
{
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One evaluation run. Written when the run starts and again, with totals, when it ends.
    /// Null means the value is missing, and Missing says why. Counts and times below zero become zero.
    /// </summary>
    public class RunTelemetry : TelemetryUsage
    {
        private long? _ProcessorCount = null;
        private long? _MemoryBytes = null;
        private long? _Cases = null;
        private long? _Trials = null;
        private long? _TrialsPassed = null;
        private long? _TrialsFailed = null;
        private long? _TrialsErrored = null;
        private long? _TrialsSkipped = null;
        private long? _Turns = null;
        private long? _Requests = null;
        private long? _JudgeRequests = null;
        private long? _Attempts = null;
        private long? _Retries = null;
        private long? _ToolCalls = null;
        private long? _Checks = null;
        private long? _ChecksPassed = null;
        private long? _ChecksFailed = null;
        private long? _ChecksNotGraded = null;
        private long? _JudgeVotes = null;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private long? _PeakConcurrency = null;
        private double? _Score = null;
        private long? _DroppedRecords = null;
        private long? _DroppedContent = null;
        private long? _SinkFailures = null;

        /// <inheritdoc />
        [JsonIgnore]
        public override TelemetryRecordKindEnum Kind
        {
            get { return TelemetryRecordKindEnum.Run; }
        }

        /// <summary>
        /// Hash of every setting that affects results.
        /// </summary>
        public string? ConfigurationHash { get; set; }

        /// <summary>
        /// Name of the run profile.
        /// </summary>
        public string? Profile { get; set; }

        /// <summary>
        /// Resolved settings by name.
        /// </summary>
        public Dictionary<string, string>? Settings { get; set; }

        /// <summary>
        /// Which layer supplied each setting.
        /// </summary>
        public Dictionary<string, string>? SettingOrigins { get; set; }

        /// <summary>
        /// Case generation seed.
        /// Any value is valid.
        /// </summary>
        public long? Seed { get; set; }

        /// <summary>
        /// Version of each suite, by suite id.
        /// </summary>
        public Dictionary<string, string>? SuiteVersions { get; set; }

        /// <summary>
        /// SHA-256 of each suite, by suite id.
        /// </summary>
        public Dictionary<string, string>? SuiteHashes { get; set; }

        /// <summary>
        /// Version of each task pack, by pack id.
        /// </summary>
        public Dictionary<string, string>? PackVersions { get; set; }

        /// <summary>
        /// SHA-256 of each task pack, by pack id.
        /// </summary>
        public Dictionary<string, string>? PackHashes { get; set; }

        /// <summary>
        /// Waffle version.
        /// </summary>
        public string? WaffleVersion { get; set; }

        /// <summary>
        /// Commit Waffle was built from.
        /// </summary>
        public string? WaffleCommit { get; set; }

        /// <summary>
        /// .NET runtime.
        /// </summary>
        public string? Runtime { get; set; }

        /// <summary>
        /// Operating system.
        /// </summary>
        public string? Os { get; set; }

        /// <summary>
        /// Processor architecture and core count.
        /// </summary>
        public string? Cpu { get; set; }

        /// <summary>
        /// Processors available to the process.
        /// Minimum 0.
        /// </summary>
        public long? ProcessorCount
        {
            get { return _ProcessorCount; }
            set { _ProcessorCount = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Memory available to the process.
        /// Minimum 0.
        /// </summary>
        public long? MemoryBytes
        {
            get { return _MemoryBytes; }
            set { _MemoryBytes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Graphics processors, where the operating system lists them in a file.
        /// </summary>
        public string? Gpu { get; set; }

        /// <summary>
        /// Whether the run took place in a container.
        /// </summary>
        public bool? Container { get; set; }

        /// <summary>
        /// Offset of the local time zone from UTC.
        /// Any value is valid.
        /// </summary>
        public long? TimeZoneOffsetMinutes { get; set; }

        /// <summary>
        /// What ran the evaluation, for example library, cli, server or a runner name.
        /// </summary>
        public string? Executor { get; set; }

        /// <summary>
        /// Command line with secret values removed.
        /// </summary>
        public string? CommandLine { get; set; }

        /// <summary>
        /// Labels given by the host. Waffle does not interpret them.
        /// </summary>
        public Dictionary<string, string>? Labels { get; set; }

        /// <summary>
        /// How the subject is reached: api, harness, command or custom.
        /// </summary>
        public string? Access { get; set; }

        /// <summary>
        /// Provider of the subject.
        /// </summary>
        public string? Provider { get; set; }

        /// <summary>
        /// Model asked for.
        /// </summary>
        public string? RequestedModel { get; set; }

        /// <summary>
        /// Model the endpoint said it used.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Host and port of the subject's endpoint.
        /// </summary>
        public string? EndpointHost { get; set; }

        /// <summary>
        /// Judge model.
        /// </summary>
        public string? JudgeModel { get; set; }

        /// <summary>
        /// Provider of the judge.
        /// </summary>
        public string? JudgeProvider { get; set; }

        /// <summary>
        /// Capture level: summary, standard or full.
        /// </summary>
        public string? TelemetryLevel { get; set; }

        /// <summary>
        /// Whether content was captured. Absent when it followed the transcript setting.
        /// </summary>
        public bool? CaptureContent { get; set; }

        /// <summary>
        /// Cases recorded.
        /// Minimum 0.
        /// </summary>
        public long? Cases
        {
            get { return _Cases; }
            set { _Cases = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials recorded.
        /// Minimum 0.
        /// </summary>
        public long? Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that passed every required check.
        /// Minimum 0.
        /// </summary>
        public long? TrialsPassed
        {
            get { return _TrialsPassed; }
            set { _TrialsPassed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials with a failed check.
        /// Minimum 0.
        /// </summary>
        public long? TrialsFailed
        {
            get { return _TrialsFailed; }
            set { _TrialsFailed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that ended with an error or time limit.
        /// Minimum 0.
        /// </summary>
        public long? TrialsErrored
        {
            get { return _TrialsErrored; }
            set { _TrialsErrored = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Trials that were not applicable, canceled or not run.
        /// Minimum 0.
        /// </summary>
        public long? TrialsSkipped
        {
            get { return _TrialsSkipped; }
            set { _TrialsSkipped = Guard.AtLeastZero(value); }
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
        /// Requests to the judge.
        /// Minimum 0.
        /// </summary>
        public long? JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Attempts of all requests, retries included.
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
        /// Checks made.
        /// Minimum 0.
        /// </summary>
        public long? Checks
        {
            get { return _Checks; }
            set { _Checks = Guard.AtLeastZero(value); }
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
        /// Judge votes.
        /// Minimum 0.
        /// </summary>
        public long? JudgeVotes
        {
            get { return _JudgeVotes; }
            set { _JudgeVotes = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens used by the judge. They are not part of inputTokens.
        /// Minimum 0.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens used by the judge. They are not part of outputTokens.
        /// Minimum 0.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Most requests that were open at the same time.
        /// Minimum 0.
        /// </summary>
        public long? PeakConcurrency
        {
            get { return _PeakConcurrency; }
            set { _PeakConcurrency = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Overall score.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Whether the evaluation was complete.
        /// </summary>
        public bool? Complete { get; set; }

        /// <summary>
        /// Why the evaluation was incomplete.
        /// </summary>
        public string? IncompleteReason { get; set; }

        /// <summary>
        /// Whether every record and all captured content was delivered.
        /// </summary>
        public bool? TelemetryComplete { get; set; }

        /// <summary>
        /// Records lost because storage could not keep up or failed.
        /// Minimum 0.
        /// </summary>
        public long? DroppedRecords
        {
            get { return _DroppedRecords; }
            set { _DroppedRecords = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Records that lost their content because storage could not keep up.
        /// Minimum 0.
        /// </summary>
        public long? DroppedContent
        {
            get { return _DroppedContent; }
            set { _DroppedContent = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Failed deliveries, including those that worked when repeated.
        /// Minimum 0.
        /// </summary>
        public long? SinkFailures
        {
            get { return _SinkFailures; }
            set { _SinkFailures = Guard.AtLeastZero(value); }
        }
    }
}

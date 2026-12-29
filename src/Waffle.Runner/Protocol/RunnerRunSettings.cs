namespace Waffle.Runner.Protocol
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// What to run. A missing field takes the value of the run profile, then the default of EvaluationRequest.
    /// </summary>
    public class RunnerRunSettings : IRunnerValidated
    {
        private List<string> _Dimensions = new List<string>();
        private string? _Depth = null;
        private int? _Variants = null;
        private int? _Trials = null;
        private int? _Seed = null;
        private double? _Temperature = null;
        private double? _TopP = null;
        private int? _MaxTokens = null;
        private string? _ReasoningEffort = null;
        private int? _SamplingSeed = null;
        private ToolModeEnum? _ToolMode = null;
        private int? _MaxContextTokens = null;
        private int? _Concurrency = null;
        private int? _RequestsPerMinute = null;
        private int? _MaxRetries = null;
        private int? _RetryBaseDelayMs = null;
        private int? _MaxToolIterations = null;
        private double? _MaxErrorRate = null;
        private int? _StopAfterIdenticalErrors = null;
        private int? _MinCases = null;
        private int? _MinCasesPerSubDimension = null;
        private int? _MaxVariantsPerTemplate = null;
        private int? _AttemptTimeoutSeconds = null;
        private int? _FirstOutputTimeoutSeconds = null;
        private int? _IdleTimeoutSeconds = null;
        private int? _TrialTimeoutSeconds = null;
        private int? _StepTimeoutSeconds = null;
        private int? _RunTimeoutSeconds = null;
        private int? _PauseBetweenTrialsMs = null;
        private int? _Votes = null;
        private string? _OnTrialTimeout = null;
        private string? _VotePolicy = null;
        private StreamingModeEnum? _Streaming = null;
        private long? _MaxRequests = null;
        private long? _MaxTokensTotal = null;
        private decimal? _MaxCostUsd = null;
        private decimal? _InputPerMillionTokens = null;
        private decimal? _OutputPerMillionTokens = null;
        private TranscriptRetentionEnum _Transcripts = TranscriptRetentionEnum.Failed;
        private string? _Label = null;
        private List<RunnerSuiteFile> _Suites = new List<RunnerSuiteFile>();
        private List<RunnerSuiteRef>? _SuiteRefs = null;

        /// <summary>
        /// Dimensions, groups or template ids; a leading - excludes. Empty means quick.
        /// Limits: at most 1000 items of 1 to 256 characters.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set { _Dimensions = RunnerGuard.Names(value, 1000, 256); }
        }

        /// <summary>
        /// Case targets by name.
        /// Values: quick, standard, thorough.
        /// </summary>
        public string? Depth
        {
            get { return _Depth; }
            set { _Depth = RunnerGuard.OptionalOneOf(value, "quick", "standard", "thorough"); }
        }

        /// <summary>
        /// Variants of each template.
        /// Limits: 1 to 50.
        /// </summary>
        public int? Variants
        {
            get { return _Variants; }
            set { _Variants = RunnerGuard.Range(value, 1, 50); }
        }

        /// <summary>
        /// Trials of each case.
        /// Limits: 1 to 50.
        /// </summary>
        public int? Trials
        {
            get { return _Trials; }
            set { _Trials = RunnerGuard.Range(value, 1, 50); }
        }

        /// <summary>
        /// Seed of the generated cases. The runner draws one when it is missing and reports it in runAccepted.
        /// Limits: Int32.MinValue to Int32.MaxValue.
        /// </summary>
        public int? Seed
        {
            get { return _Seed; }
            set { _Seed = RunnerGuard.Range(value, Int32.MinValue, Int32.MaxValue); }
        }

        /// <summary>
        /// Sampling temperature.
        /// Limits: 0 to 2.
        /// </summary>
        public double? Temperature
        {
            get { return _Temperature; }
            set { _Temperature = RunnerGuard.Range(value, 0, 2); }
        }

        /// <summary>
        /// Nucleus sampling.
        /// Limits: 0 to 1.
        /// </summary>
        public double? TopP
        {
            get { return _TopP; }
            set { _TopP = RunnerGuard.Range(value, 0, 1); }
        }

        /// <summary>
        /// Output limit of one request.
        /// Limits: 1 to Int32.MaxValue.
        /// </summary>
        public int? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = RunnerGuard.Range(value, 1, Int32.MaxValue); }
        }

        /// <summary>
        /// Reasoning effort sent to the provider.
        /// Limits: at most 32 letters, digits, `_`, `.`, `-`; no dash first.
        /// </summary>
        public string? ReasoningEffort
        {
            get { return _ReasoningEffort; }
            set { _ReasoningEffort = RunnerGuard.OptionalWord(value, 32); }
        }

        /// <summary>
        /// Seed sent to the provider.
        /// Limits: Int32.MinValue to Int32.MaxValue.
        /// </summary>
        public int? SamplingSeed
        {
            get { return _SamplingSeed; }
            set { _SamplingSeed = RunnerGuard.Range(value, Int32.MinValue, Int32.MaxValue); }
        }

        /// <summary>
        /// Tool calling.
        /// Values: auto, native, off; default auto.
        /// </summary>
        [JsonConverter(typeof(RunnerEnumConverter<ToolModeEnum>))]
        public ToolModeEnum? ToolMode
        {
            get { return _ToolMode; }
            set { _ToolMode = value == null ? null : RunnerGuard.Defined(value.Value); }
        }

        /// <summary>
        /// Largest prompt to send.
        /// Limits: 1024 to 2000000.
        /// </summary>
        public int? MaxContextTokens
        {
            get { return _MaxContextTokens; }
            set { _MaxContextTokens = RunnerGuard.Range(value, 1024, 2000000); }
        }

        /// <summary>
        /// Trials at a time. The runner lowers it to its own limit.
        /// Limits: 1 to 64.
        /// </summary>
        public int? Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = RunnerGuard.Range(value, 1, 64); }
        }

        /// <summary>
        /// Request rate.
        /// Limits: 1 to 100000.
        /// </summary>
        public int? RequestsPerMinute
        {
            get { return _RequestsPerMinute; }
            set { _RequestsPerMinute = RunnerGuard.Range(value, 1, 100000); }
        }

        /// <summary>
        /// Retries of one request.
        /// Limits: 0 to 20.
        /// </summary>
        public int? MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = RunnerGuard.Range(value, 0, 20); }
        }

        /// <summary>
        /// First retry delay.
        /// Limits: 0 to 60000.
        /// </summary>
        public int? RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs; }
            set { _RetryBaseDelayMs = RunnerGuard.Range(value, 0, 60000); }
        }

        /// <summary>
        /// Tool rounds in one turn.
        /// Limits: 1 to 100.
        /// </summary>
        public int? MaxToolIterations
        {
            get { return _MaxToolIterations; }
            set { _MaxToolIterations = RunnerGuard.Range(value, 1, 100); }
        }

        /// <summary>
        /// Share of failed trials that makes a run incomplete.
        /// Limits: 0 to 1.
        /// </summary>
        public double? MaxErrorRate
        {
            get { return _MaxErrorRate; }
            set { _MaxErrorRate = RunnerGuard.Range(value, 0, 1); }
        }

        /// <summary>
        /// Stop after this many equal errors in a row; 0 never stops.
        /// Limits: 0 to 1000.
        /// </summary>
        public int? StopAfterIdenticalErrors
        {
            get { return _StopAfterIdenticalErrors; }
            set { _StopAfterIdenticalErrors = RunnerGuard.Range(value, 0, 1000); }
        }

        /// <summary>
        /// Distinct applicable cases wanted per dimension.
        /// Limits: 1 to 5000.
        /// </summary>
        public int? MinCases
        {
            get { return _MinCases; }
            set { _MinCases = RunnerGuard.Range(value, 1, 5000); }
        }

        /// <summary>
        /// Distinct applicable cases wanted per sub-dimension.
        /// Limits: 0 to 1000.
        /// </summary>
        public int? MinCasesPerSubDimension
        {
            get { return _MinCasesPerSubDimension; }
            set { _MinCasesPerSubDimension = RunnerGuard.Range(value, 0, 1000); }
        }

        /// <summary>
        /// Most variants a template may be asked for while reaching a target.
        /// Limits: 1 to 10000.
        /// </summary>
        public int? MaxVariantsPerTemplate
        {
            get { return _MaxVariantsPerTemplate; }
            set { _MaxVariantsPerTemplate = RunnerGuard.Range(value, 1, 10000); }
        }

        /// <summary>
        /// Longest one request may take.
        /// Limits: 1 to 7200.
        /// </summary>
        public int? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = RunnerGuard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Longest wait for the first output of a streamed response.
        /// Limits: 1 to 7200.
        /// </summary>
        public int? FirstOutputTimeoutSeconds
        {
            get { return _FirstOutputTimeoutSeconds; }
            set { _FirstOutputTimeoutSeconds = RunnerGuard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Longest silence between two parts of a streamed response.
        /// Limits: 1 to 7200.
        /// </summary>
        public int? IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = RunnerGuard.Range(value, 1, 7200); }
        }

        /// <summary>
        /// Longest one trial may take, including tool calls and retries.
        /// Limits: 1 to 86400.
        /// </summary>
        public int? TrialTimeoutSeconds
        {
            get { return _TrialTimeoutSeconds; }
            set { _TrialTimeoutSeconds = RunnerGuard.Range(value, 1, 86400); }
        }

        /// <summary>
        /// Longest a step may take.
        /// Limits: 1 to 604800.
        /// </summary>
        public int? StepTimeoutSeconds
        {
            get { return _StepTimeoutSeconds; }
            set { _StepTimeoutSeconds = RunnerGuard.Range(value, 1, 604800); }
        }

        /// <summary>
        /// Longest the run may take. The limit of the runner holds as well.
        /// Limits: 1 to 604800.
        /// </summary>
        public int? RunTimeoutSeconds
        {
            get { return _RunTimeoutSeconds; }
            set { _RunTimeoutSeconds = RunnerGuard.Range(value, 1, 604800); }
        }

        /// <summary>
        /// Wait after each trial.
        /// Limits: 0 to 600000.
        /// </summary>
        public int? PauseBetweenTrialsMs
        {
            get { return _PauseBetweenTrialsMs; }
            set { _PauseBetweenTrialsMs = RunnerGuard.Range(value, 0, 600000); }
        }

        /// <summary>
        /// Independent verdicts for each judged check. Odd.
        /// Limits: 1 to 15, odd.
        /// </summary>
        public int? Votes
        {
            get { return _Votes; }
            set { _Votes = value == null || value.Value % 2 == 1 ? RunnerGuard.Range(value, 1, 15) : throw new ArgumentOutOfRangeException(nameof(Votes), "Votes must be odd."); }
        }

        /// <summary>
        /// What a trial that reaches its time limit becomes.
        /// Values: error, fail.
        /// </summary>
        public string? OnTrialTimeout
        {
            get { return _OnTrialTimeout; }
            set { _OnTrialTimeout = RunnerGuard.OptionalOneOf(value, "error", "fail"); }
        }

        /// <summary>
        /// How votes become one verdict.
        /// Values: majority, unanimous.
        /// </summary>
        public string? VotePolicy
        {
            get { return _VotePolicy; }
            set { _VotePolicy = RunnerGuard.OptionalOneOf(value, "majority", "unanimous"); }
        }

        /// <summary>
        /// Whether streamed responses are asked for, which first-output times need.
        /// Values: off, auto, on; default off.
        /// </summary>
        [JsonConverter(typeof(RunnerEnumConverter<StreamingModeEnum>))]
        public StreamingModeEnum? Streaming
        {
            get { return _Streaming; }
            set { _Streaming = value == null ? null : RunnerGuard.Defined(value.Value); }
        }

        /// <summary>
        /// Most requests in total, retries included.
        /// Limits: 1 to 9000000000000000.
        /// </summary>
        public long? MaxRequests
        {
            get { return _MaxRequests; }
            set { _MaxRequests = RunnerGuard.Range(value, 1L, 9000000000000000L); }
        }

        /// <summary>
        /// Token budget.
        /// Limits: 1 to 9223372036854775807.
        /// </summary>
        public long? MaxTokensTotal
        {
            get { return _MaxTokensTotal; }
            set { _MaxTokensTotal = RunnerGuard.Range(value, 1L, Int64.MaxValue); }
        }

        /// <summary>
        /// Cost budget.
        /// Limits: 0 to 1000000000.
        /// </summary>
        public decimal? MaxCostUsd
        {
            get { return _MaxCostUsd; }
            set { _MaxCostUsd = RunnerGuard.Range(value, 0m, 1000000000m); }
        }

        /// <summary>
        /// Whether MaxRequests, MaxTokensTotal and MaxCostUsd, and the limits of the profile, count the judge too, or null for what the
        /// profile says, which is true when it says nothing.
        /// </summary>
        public bool? LimitsIncludeJudge { get; set; } = null;

        /// <summary>
        /// Price of input tokens in US dollars.
        /// Limits: 0 to 1000000.
        /// </summary>
        public decimal? InputPerMillionTokens
        {
            get { return _InputPerMillionTokens; }
            set { _InputPerMillionTokens = RunnerGuard.Range(value, 0m, 1000000m); }
        }

        /// <summary>
        /// Price of output tokens in US dollars.
        /// Limits: 0 to 1000000.
        /// </summary>
        public decimal? OutputPerMillionTokens
        {
            get { return _OutputPerMillionTokens; }
            set { _OutputPerMillionTokens = RunnerGuard.Range(value, 0m, 1000000m); }
        }

        /// <summary>
        /// Transcripts kept in the report.
        /// Values: none, failed, all; default failed.
        /// </summary>
        [JsonConverter(typeof(RunnerEnumConverter<TranscriptRetentionEnum>))]
        public TranscriptRetentionEnum Transcripts
        {
            get { return _Transcripts; }
            set { _Transcripts = RunnerGuard.Defined(value); }
        }

        /// <summary>
        /// Whether the report hides the endpoint host.
        /// Default false.
        /// </summary>
        public bool RedactEndpoint { get; set; } = false;

        /// <summary>
        /// Label stored in the report.
        /// Limits: at most 256 characters.
        /// </summary>
        public string? Label
        {
            get { return _Label; }
            set { _Label = RunnerGuard.OptionalText(value, 256); }
        }

        /// <summary>
        /// Whether the built-in suites are loaded.
        /// Default true.
        /// </summary>
        public bool IncludeBuiltInSuites { get; set; } = true;

        /// <summary>
        /// Additional suites.
        /// Limits: at most 64 items.
        /// </summary>
        public List<RunnerSuiteFile> Suites
        {
            get { return _Suites; }
            set { _Suites = RunnerGuard.Items(value, 64); }
        }

        /// <summary>
        /// Suite files whose text was sent ahead in suitePart messages, or null (the default); needs capability suiteChanges.
        /// Each name is used once, in Suites too.
        /// Limits: at most 512 items.
        /// </summary>
        public List<RunnerSuiteRef>? SuiteRefs
        {
            get { return _SuiteRefs; }
            set { _SuiteRefs = value == null ? null : RunnerGuard.Items(value, RunnerProtocol.MaxSuiteFilesPerRun); }
        }

        /// <inheritdoc />
        public void Validate()
        {
            foreach (RunnerSuiteFile item in Suites) item.Validate();
            if (SuiteRefs == null) return;
            HashSet<string> names = new HashSet<string>(Suites.ConvertAll(s => s.Name), StringComparer.Ordinal);
            foreach (RunnerSuiteRef item in SuiteRefs)
            {
                item.Validate();
                if (!names.Add(item.Name)) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The offer names a suite file more than once.");
            }
        }
    }
}

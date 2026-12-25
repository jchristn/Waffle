namespace Waffle.Configuration
{
    using System.Collections.Generic;

    /// <summary>
    /// Settings that can be given at any scope of a run profile. A null value means "not given here", so the next wider
    /// scope decides. RunSettingCatalog describes every setting: its range, steps, scopes and default.
    /// </summary>
    public class RunSettings
    {
        private int? _Seed = null;
        private int? _Trials = null;
        private int? _WarmupIterations = null;
        private int? _Repetitions = null;
        private int? _Variants = null;
        private int? _MinCases = null;
        private int? _MinCasesPerSubDimension = null;
        private int? _MaxVariantsPerTemplate = null;
        private bool? _Enabled = null;
        private int? _AttemptTimeoutSeconds = null;
        private int? _FirstOutputTimeoutSeconds = null;
        private int? _IdleTimeoutSeconds = null;
        private int? _TrialTimeoutSeconds = null;
        private int? _StepTimeoutSeconds = null;
        private int? _RunTimeoutSeconds = null;
        private string? _OnTrialTimeout = null;
        private double? _Temperature = null;
        private double? _TopP = null;
        private int? _MaxTokens = null;
        private string? _ReasoningEffort = null;
        private int? _SamplingSeed = null;
        private string? _ToolMode = null;
        private int? _MaxToolIterations = null;
        private int? _MaxContextTokens = null;
        private int? _MaxRetries = null;
        private int? _RetryBaseDelayMs = null;
        private double? _MaxErrorRate = null;
        private int? _StopAfterIdenticalErrors = null;
        private int? _Concurrency = null;
        private int? _RequestsPerMinute = null;
        private int? _PauseBetweenTrialsMs = null;
        private string? _Judge = null;
        private int? _Votes = null;
        private string? _VotePolicy = null;
        private List<int>? _InputTokens = null;
        private int? _OutputTokens = null;
        private List<int>? _ConcurrencyLevels = null;
        private string? _TelemetryLevel = null;
        private bool? _CaptureContent = null;
        private string? _Streaming = null;

        /// <summary>
        /// Case generation seed. Drawn at random when absent.
        /// Minimum 0, maximum 2147483647.
        /// </summary>
        public int? Seed
        {
            get { return _Seed; }
            set { _Seed = (int?)RunSettingCatalog.Checked("seed", value); }
        }

        /// <summary>
        /// Times each case or task runs.
        /// Minimum 1, maximum 50. Built-in default 3.
        /// </summary>
        public int? Trials
        {
            get { return _Trials; }
            set { _Trials = (int?)RunSettingCatalog.Checked("trials", value); }
        }

        /// <summary>
        /// Unmeasured requests sent before a probe is measured.
        /// Minimum 0, maximum 100. Built-in default 1.
        /// </summary>
        public int? WarmupIterations
        {
            get { return _WarmupIterations; }
            set { _WarmupIterations = (int?)RunSettingCatalog.Checked("warmupIterations", value); }
        }

        /// <summary>
        /// Measured requests per probe and workload.
        /// Minimum 1, maximum 10000. Built-in default 5.
        /// </summary>
        public int? Repetitions
        {
            get { return _Repetitions; }
            set { _Repetitions = (int?)RunSettingCatalog.Checked("repetitions", value); }
        }

        /// <summary>
        /// Fixed number of variants per template. Replaces the case targets where it is given.
        /// Minimum 1, maximum 50.
        /// </summary>
        public int? Variants
        {
            get { return _Variants; }
            set { _Variants = (int?)RunSettingCatalog.Checked("variants", value); }
        }

        /// <summary>
        /// Distinct applicable cases wanted per dimension.
        /// Minimum 1, maximum 5000. Built-in default 60.
        /// </summary>
        public int? MinCases
        {
            get { return _MinCases; }
            set { _MinCases = (int?)RunSettingCatalog.Checked("minCases", value); }
        }

        /// <summary>
        /// Distinct applicable cases wanted per sub-dimension.
        /// Minimum 0, maximum 1000. Built-in default 0.
        /// </summary>
        public int? MinCasesPerSubDimension
        {
            get { return _MinCasesPerSubDimension; }
            set { _MinCasesPerSubDimension = (int?)RunSettingCatalog.Checked("minCasesPerSubDimension", value); }
        }

        /// <summary>
        /// Most variants a template may be asked for while reaching a target.
        /// Minimum 1, maximum 10000. Built-in default 500.
        /// </summary>
        public int? MaxVariantsPerTemplate
        {
            get { return _MaxVariantsPerTemplate; }
            set { _MaxVariantsPerTemplate = (int?)RunSettingCatalog.Checked("maxVariantsPerTemplate", value); }
        }

        /// <summary>
        /// Whether this part of the run is included.
        /// Built-in default true.
        /// </summary>
        public bool? Enabled
        {
            get { return _Enabled; }
            set { _Enabled = (bool?)RunSettingCatalog.Checked("enabled", value); }
        }

        /// <summary>
        /// Longest one request may take. The subject's own timeout applies when absent.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = (int?)RunSettingCatalog.Checked("attemptTimeoutSeconds", value); }
        }

        /// <summary>
        /// Longest wait for the first output of a streamed response.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? FirstOutputTimeoutSeconds
        {
            get { return _FirstOutputTimeoutSeconds; }
            set { _FirstOutputTimeoutSeconds = (int?)RunSettingCatalog.Checked("firstOutputTimeoutSeconds", value); }
        }

        /// <summary>
        /// Longest silence between two parts of a streamed response.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = (int?)RunSettingCatalog.Checked("idleTimeoutSeconds", value); }
        }

        /// <summary>
        /// Longest one trial may take, including its tool calls and retries.
        /// Minimum 1, maximum 86400.
        /// </summary>
        public int? TrialTimeoutSeconds
        {
            get { return _TrialTimeoutSeconds; }
            set { _TrialTimeoutSeconds = (int?)RunSettingCatalog.Checked("trialTimeoutSeconds", value); }
        }

        /// <summary>
        /// Longest a step may take. The run is marked incomplete when it is reached.
        /// Minimum 1, maximum 604800.
        /// </summary>
        public int? StepTimeoutSeconds
        {
            get { return _StepTimeoutSeconds; }
            set { _StepTimeoutSeconds = (int?)RunSettingCatalog.Checked("stepTimeoutSeconds", value); }
        }

        /// <summary>
        /// Longest the run may take. The run is marked incomplete when it is reached.
        /// Minimum 1, maximum 604800.
        /// </summary>
        public int? RunTimeoutSeconds
        {
            get { return _RunTimeoutSeconds; }
            set { _RunTimeoutSeconds = (int?)RunSettingCatalog.Checked("runTimeoutSeconds", value); }
        }

        /// <summary>
        /// error records a timed out trial as an error, which counts toward the error rate. fail records it as a failed trial.
        /// Values: error, fail. Built-in default error.
        /// </summary>
        public string? OnTrialTimeout
        {
            get { return _OnTrialTimeout; }
            set { _OnTrialTimeout = (string?)RunSettingCatalog.Checked("onTrialTimeout", value); }
        }

        /// <summary>
        /// Sampling temperature. Provider default when absent.
        /// Minimum 0, maximum 2.
        /// </summary>
        public double? Temperature
        {
            get { return _Temperature; }
            set { _Temperature = (double?)RunSettingCatalog.Checked("temperature", value); }
        }

        /// <summary>
        /// Nucleus sampling. Provider default when absent.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double? TopP
        {
            get { return _TopP; }
            set { _TopP = (double?)RunSettingCatalog.Checked("topP", value); }
        }

        /// <summary>
        /// Most output tokens per response. Provider default when absent.
        /// Minimum 1, maximum 2000000.
        /// </summary>
        public int? MaxTokens
        {
            get { return _MaxTokens; }
            set { _MaxTokens = (int?)RunSettingCatalog.Checked("maxTokens", value); }
        }

        /// <summary>
        /// Reasoning effort, passed through to providers that support it.
        /// </summary>
        public string? ReasoningEffort
        {
            get { return _ReasoningEffort; }
            set { _ReasoningEffort = (string?)RunSettingCatalog.Checked("reasoningEffort", value); }
        }

        /// <summary>
        /// Seed sent to providers that support one.
        /// Minimum 0, maximum 2147483647.
        /// </summary>
        public int? SamplingSeed
        {
            get { return _SamplingSeed; }
            set { _SamplingSeed = (int?)RunSettingCatalog.Checked("samplingSeed", value); }
        }

        /// <summary>
        /// Whether tools are offered to the subject.
        /// Values: auto, native, off. Built-in default auto.
        /// </summary>
        public string? ToolMode
        {
            get { return _ToolMode; }
            set { _ToolMode = (string?)RunSettingCatalog.Checked("toolMode", value); }
        }

        /// <summary>
        /// Most rounds of tool calls per turn.
        /// Minimum 1, maximum 100. Built-in default 12.
        /// </summary>
        public int? MaxToolIterations
        {
            get { return _MaxToolIterations; }
            set { _MaxToolIterations = (int?)RunSettingCatalog.Checked("maxToolIterations", value); }
        }

        /// <summary>
        /// Largest prompt to generate.
        /// Minimum 1024, maximum 2000000. Built-in default 32768.
        /// </summary>
        public int? MaxContextTokens
        {
            get { return _MaxContextTokens; }
            set { _MaxContextTokens = (int?)RunSettingCatalog.Checked("maxContextTokens", value); }
        }

        /// <summary>
        /// Retries of a transient failure.
        /// Minimum 0, maximum 20. Built-in default 4.
        /// </summary>
        public int? MaxRetries
        {
            get { return _MaxRetries; }
            set { _MaxRetries = (int?)RunSettingCatalog.Checked("maxRetries", value); }
        }

        /// <summary>
        /// First retry delay. It doubles for each further retry.
        /// Minimum 0, maximum 60000. Built-in default 1000.
        /// </summary>
        public int? RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs; }
            set { _RetryBaseDelayMs = (int?)RunSettingCatalog.Checked("retryBaseDelayMs", value); }
        }

        /// <summary>
        /// Error rate above which the run is marked incomplete.
        /// Minimum 0, maximum 1. Built-in default 0.05.
        /// </summary>
        public double? MaxErrorRate
        {
            get { return _MaxErrorRate; }
            set { _MaxErrorRate = (double?)RunSettingCatalog.Checked("maxErrorRate", value); }
        }

        /// <summary>
        /// Stop when this many first trials fail with the same error. 0 never stops.
        /// Minimum 0, maximum 1000. Built-in default 5.
        /// </summary>
        public int? StopAfterIdenticalErrors
        {
            get { return _StopAfterIdenticalErrors; }
            set { _StopAfterIdenticalErrors = (int?)RunSettingCatalog.Checked("stopAfterIdenticalErrors", value); }
        }

        /// <summary>
        /// Trials that run at the same time within this scope.
        /// Minimum 1, maximum 64. Built-in default 4.
        /// </summary>
        public int? Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = (int?)RunSettingCatalog.Checked("concurrency", value); }
        }

        /// <summary>
        /// Request rate limit within this scope.
        /// Minimum 1, maximum 100000.
        /// </summary>
        public int? RequestsPerMinute
        {
            get { return _RequestsPerMinute; }
            set { _RequestsPerMinute = (int?)RunSettingCatalog.Checked("requestsPerMinute", value); }
        }

        /// <summary>
        /// Wait after each trial before its place is given to the next.
        /// Minimum 0, maximum 600000. Built-in default 0.
        /// </summary>
        public int? PauseBetweenTrialsMs
        {
            get { return _PauseBetweenTrialsMs; }
            set { _PauseBetweenTrialsMs = (int?)RunSettingCatalog.Checked("pauseBetweenTrialsMs", value); }
        }

        /// <summary>
        /// Name of the judge to use. The run's main judge when absent.
        /// </summary>
        public string? Judge
        {
            get { return _Judge; }
            set { _Judge = (string?)RunSettingCatalog.Checked("judge", value); }
        }

        /// <summary>
        /// Independent verdicts per rubric check. Must be odd.
        /// Minimum 1, maximum 15. Built-in default 1.
        /// </summary>
        public int? Votes
        {
            get { return _Votes; }
            set { _Votes = (int?)RunSettingCatalog.Checked("votes", value); }
        }

        /// <summary>
        /// How votes become one verdict.
        /// Values: majority, unanimous. Built-in default majority.
        /// </summary>
        public string? VotePolicy
        {
            get { return _VotePolicy; }
            set { _VotePolicy = (string?)RunSettingCatalog.Checked("votePolicy", value); }
        }

        /// <summary>
        /// Input sizes to measure.
        /// Minimum 1, maximum 2000000. Built-in default 4000, 32000.
        /// </summary>
        public List<int>? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = (List<int>?)RunSettingCatalog.Checked("inputTokens", value); }
        }

        /// <summary>
        /// Output tokens to ask for.
        /// Minimum 1, maximum 100000. Built-in default 256.
        /// </summary>
        public int? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = (int?)RunSettingCatalog.Checked("outputTokens", value); }
        }

        /// <summary>
        /// Simultaneous requests to measure in the concurrency probe.
        /// Minimum 1, maximum 1024. Built-in default 1, 2, 4.
        /// </summary>
        public List<int>? ConcurrencyLevels
        {
            get { return _ConcurrencyLevels; }
            set { _ConcurrencyLevels = (List<int>?)RunSettingCatalog.Checked("concurrencyLevels", value); }
        }

        /// <summary>
        /// How much telemetry is recorded.
        /// Values: summary, standard, full. Built-in default standard.
        /// </summary>
        public string? TelemetryLevel
        {
            get { return _TelemetryLevel; }
            set { _TelemetryLevel = (string?)RunSettingCatalog.Checked("telemetryLevel", value); }
        }

        /// <summary>
        /// Record request and response bodies. On at the full level unless turned off.
        /// </summary>
        public bool? CaptureContent
        {
            get { return _CaptureContent; }
            set { _CaptureContent = (bool?)RunSettingCatalog.Checked("captureContent", value); }
        }

        /// <summary>
        /// Ask for streamed responses, which first-output times need.
        /// Values: off, auto, on. Built-in default off.
        /// </summary>
        public string? Streaming
        {
            get { return _Streaming; }
            set { _Streaming = (string?)RunSettingCatalog.Checked("streaming", value); }
        }

        /// <summary>
        /// Usage limits, for the run or one step.
        /// </summary>
        public RunLimits? Limits { get; set; }

        /// <summary>
        /// Copy the settings.
        /// </summary>
        /// <returns>A copy that shares nothing with this instance.</returns>
        public RunSettings Clone()
        {
            RunSettings ret = new RunSettings();
            foreach (RunSettingDescriptor d in RunSettingCatalog.All)
            {
                object? value = d.Get(this);
                if (value != null) d.Set(ret, value is List<int> list ? new List<int>(list) : value);
            }
            return ret;
        }
    }
}

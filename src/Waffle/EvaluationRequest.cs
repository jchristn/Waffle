namespace Waffle
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Packs;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Subjects;
    using Waffle.Suites;
    using Waffle.Telemetry;

    /// <summary>
    /// Everything a run needs. Validated by WaffleEvaluator before anything is sent.
    /// </summary>
    /// <remarks>
    /// With a Profile, a value counts as given here once its property (or the property of Targets or Sampling) has been
    /// assigned a value that is not null, even when that value equals the default. A given value replaces the profile's
    /// run and step values, and the profile's dimension, sub-dimension and template values still win over it. A property that
    /// was never assigned leaves the profile alone. ExplicitSettings returns the given values.
    /// </remarks>
    public class EvaluationRequest
    {
        private List<string> _Dimensions = new List<string> { DimensionCatalog.DefaultSelection };
        private bool _DimensionsGiven = false;
        private int? _Variants = null;
        private CaseTargets _Targets = new CaseTargets();
        private int? _Trials = null;
        private SamplingSettings _Sampling = new SamplingSettings();
        private int? _MaxContextTokens = null;
        private int? _Concurrency = null;
        private int? _RequestsPerMinute = null;
        private int? _MaxRetries = null;
        private int? _RetryBaseDelayMs = null;
        private int? _MaxToolIterations = null;
        private double? _MaxErrorRate = null;
        private int? _StopAfterIdenticalErrors = null;
        private long? _MaxTokensTotal = null;
        private decimal? _MaxCostUsd = null;
        private PricingSettings _Pricing = new PricingSettings();
        private List<string> _SuiteDirectories = new List<string>();
        private List<ISuiteSource> _SuiteSources = new List<ISuiteSource>();
        private List<string> _SecretValues = new List<string>();
        private ScoringSettings _Scoring = new ScoringSettings();
        private ToolModeEnum? _ToolMode = null;
        private Dictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private string? _RunId = null;
        private Dictionary<string, IJudge> _Judges = new Dictionary<string, IJudge>(StringComparer.Ordinal);
        private int? _Votes = null;
        private string? _VotePolicy = null;
        private StreamingModeEnum? _Streaming = null;
        private int? _AttemptTimeoutSeconds = null;
        private int? _FirstOutputTimeoutSeconds = null;
        private int? _IdleTimeoutSeconds = null;
        private int? _TrialTimeoutSeconds = null;
        private int? _StepTimeoutSeconds = null;
        private int? _RunTimeoutSeconds = null;
        private string? _OnTrialTimeout = null;
        private Dictionary<RunStepEnum, string> _SkippedSteps = new Dictionary<RunStepEnum, string>();
        private int? _PauseBetweenTrialsMs = null;
        private long? _MaxRequests = null;
        private LimiterScopeEnum _LimiterScope = LimiterScopeEnum.Request;
        private TranscriptRetentionEnum _Transcripts = TranscriptRetentionEnum.Failed;

        /// <summary>
        /// The model under test. Required.
        /// </summary>
        public ISubject? Subject { get; set; }

        /// <summary>
        /// Judge for rubric checks, or null (rubric checks are then NotGraded).
        /// </summary>
        public IJudge? Judge { get; set; }

        /// <summary>
        /// Dimensions, sub-dimensions, template ids and presets; a leading "-" excludes. Default quick.
        /// Not null.
        /// </summary>
        public List<string> Dimensions
        {
            get { return _Dimensions; }
            set
            {
                _Dimensions = Guard.Required(value, "EvaluationRequest.Dimensions");
                _DimensionsGiven = true;
            }
        }

        /// <summary>
        /// Fixed variants per template, 1 to 50, or null (the default) to generate cases up to Targets instead.
        /// With a fixed count every template gets exactly that many variants and repeated cases are kept.
        /// Minimum 1, maximum 50.
        /// </summary>
        public int? Variants
        {
            get { return _Variants; }
            set { _Variants = Guard.Setting(value, 1, 50); }
        }

        /// <summary>
        /// Case targets used when Variants is null. Default: at least 60 distinct applicable cases per dimension
        /// (the standard depth). See CaseTargets.ForDepth.
        /// Not null.
        /// </summary>
        public CaseTargets Targets
        {
            get { return _Targets; }
            set { _Targets = Guard.Required(value, "EvaluationRequest.Targets"); }
        }

        /// <summary>
        /// Trials per case, 1 to 50. Default 3.
        /// Minimum 1, maximum 50.
        /// </summary>
        public int Trials
        {
            get { return _Trials ?? 3; }
            set { _Trials = Guard.Setting(value, 1, 50); }
        }

        /// <summary>
        /// Seed for every random choice; null draws one and records it.
        /// Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Sampling settings sent with every request.
        /// Not null.
        /// </summary>
        public SamplingSettings Sampling
        {
            get { return _Sampling; }
            set { _Sampling = Guard.Required(value, "EvaluationRequest.Sampling"); }
        }

        /// <summary>
        /// Tool calling mode. Default Auto.
        /// </summary>
        public ToolModeEnum ToolMode
        {
            get { return _ToolMode ?? ToolModeEnum.Auto; }
            set { _ToolMode = Guard.Defined(value); }
        }

        /// <summary>
        /// Upper bound for long-context cases in estimated tokens, 1024 to 2000000. Default 32768.
        /// Minimum 1024, maximum 2000000.
        /// </summary>
        public int MaxContextTokens
        {
            get { return _MaxContextTokens ?? 32768; }
            set { _MaxContextTokens = Guard.Setting(value, 1024, 2000000); }
        }

        /// <summary>
        /// Trials in flight, 1 to 64. Default 4.
        /// Minimum 1, maximum 64.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency ?? 4; }
            set { _Concurrency = Guard.Setting(value, 1, 64); }
        }

        /// <summary>
        /// Requests per minute cap, or null for unlimited.
        /// Minimum 1, maximum 100000.
        /// </summary>
        public int? RequestsPerMinute
        {
            get { return _RequestsPerMinute; }
            set { _RequestsPerMinute = Guard.Setting(value, 1, 100000); }
        }

        /// <summary>
        /// Retries for transient errors, 0 to 20. Default 4.
        /// Minimum 0, maximum 20.
        /// </summary>
        public int MaxRetries
        {
            get { return _MaxRetries ?? 4; }
            set { _MaxRetries = Guard.Setting(value, 0, 20); }
        }

        /// <summary>
        /// Base delay of the exponential backoff in milliseconds, 0 to 60000. Default 1000.
        /// Minimum 0, maximum 60000.
        /// </summary>
        public int RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs ?? 1000; }
            set { _RetryBaseDelayMs = Guard.Setting(value, 0, 60000); }
        }

        /// <summary>
        /// Tool loop limit per turn, 1 to 100. Default 12.
        /// Minimum 1, maximum 100.
        /// </summary>
        public int MaxToolIterations
        {
            get { return _MaxToolIterations ?? 12; }
            set { _MaxToolIterations = Guard.Setting(value, 1, 100); }
        }

        /// <summary>
        /// Error rate above which the run is incomplete, 0 to 1. Default 0.05.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double MaxErrorRate
        {
            get { return _MaxErrorRate ?? 0.05; }
            set { _MaxErrorRate = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Stop the run early when this many trials in a row fail with the same error before any trial succeeds (for
        /// example a wrong model name or a missing API key). 0 never stops early. Default 5, range 0 to 1000.
        /// Minimum 0, maximum 1000.
        /// </summary>
        public int StopAfterIdenticalErrors
        {
            get { return _StopAfterIdenticalErrors ?? 5; }
            set { _StopAfterIdenticalErrors = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// Token budget, or null. A request is sent only when the tokens used, the requests in flight and the most this
        /// request may use fit in it; otherwise the run stops cleanly and is incomplete. Without Sampling.MaxTokens an
        /// estimate is used (RunBudget.DefaultOutputTokens).
        /// Minimum 1.
        /// </summary>
        public long? MaxTokensTotal
        {
            get { return _MaxTokensTotal; }
            set { _MaxTokensTotal = Guard.Setting(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Cost budget, or null. Checked before each request like MaxTokensTotal. Needs pricing.
        /// Minimum 0.
        /// </summary>
        public decimal? MaxCostUsd
        {
            get { return _MaxCostUsd; }
            set { _MaxCostUsd = Guard.Setting(value, 0, Decimal.MaxValue); }
        }

        /// <summary>
        /// Prices for cost estimates.
        /// Not null.
        /// </summary>
        public PricingSettings Pricing
        {
            get { return _Pricing; }
            set { _Pricing = Guard.Required(value, "EvaluationRequest.Pricing"); }
        }

        /// <summary>
        /// Extra suite folders (holdout cases).
        /// </summary>
        public List<string> SuiteDirectories
        {
            get { return _SuiteDirectories; }
            set { _SuiteDirectories = value ?? new List<string>(); }
        }

        /// <summary>
        /// Extra suite sources implemented in code.
        /// </summary>
        public List<ISuiteSource> SuiteSources
        {
            get { return _SuiteSources; }
            set { _SuiteSources = value ?? new List<ISuiteSource>(); }
        }

        /// <summary>
        /// Include the embedded suites. Default true.
        /// </summary>
        public bool IncludeBuiltInSuites { get; set; } = true;

        /// <summary>
        /// Transcript retention. Default Failed.
        /// </summary>
        /// <exception cref="Waffle.Exceptions.WaffleConfigurationException">Not a known value.</exception>
        public TranscriptRetentionEnum Transcripts
        {
            get { return _Transcripts; }
            set { _Transcripts = Guard.Known(value); }
        }

        /// <summary>
        /// Replace the endpoint host with *** in the report, and leave out the name of the computer.
        /// Any value is valid. Default false.
        /// </summary>
        public bool RedactEndpoint { get; set; } = false;

        /// <summary>
        /// Run label.
        /// </summary>
        public string? Label { get; set; }

        /// <summary>
        /// Command line for provenance, already redacted by the caller. Secrets are redacted again from known values.
        /// </summary>
        public string? CommandLine { get; set; }

        /// <summary>
        /// Secret values to scrub from anything written to the report (API keys, header values).
        /// </summary>
        public List<string> SecretValues
        {
            get { return _SecretValues; }
            set { _SecretValues = value ?? new List<string>(); }
        }

        /// <summary>
        /// Keep harness sandboxes for inspection.
        /// </summary>
        public bool KeepSandboxes { get; set; } = false;

        /// <summary>
        /// Folder under which harness sandboxes are created; null uses the system temp folder.
        /// </summary>
        public string? SandboxRoot { get; set; }

        /// <summary>
        /// Scoring thresholds.
        /// Not null.
        /// </summary>
        public ScoringSettings Scoring
        {
            get { return _Scoring; }
            set { _Scoring = Guard.Required(value, "EvaluationRequest.Scoring"); }
        }

        /// <summary>
        /// Run profile, or null (the default). Values given on this request replace the profile's run and step values.
        /// </summary>
        public RunProfile? Profile { get; set; }

        /// <summary>
        /// Shared limiter that grants a place for each request, or null (the default) for no limit beyond Concurrency. Never
        /// disposed by Waffle.
        /// </summary>
        public IConcurrencyLimiter? Limiter { get; set; }

        /// <summary>
        /// What one lease of Limiter covers. Request (the default): one attempt of the subject or the judge. Run: the
        /// whole run, so that no other work of the limiter gets in between; the limiter is then asked once.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public LimiterScopeEnum LimiterScope
        {
            get { return _LimiterScope; }
            set { _LimiterScope = Guard.Defined(value); }
        }

        /// <summary>
        /// Budget shared with other evaluators, or null (the default). It is asked before every request to the subject, in
        /// addition to the limits of this request, and told the real use afterwards. Judge requests are not counted.
        /// </summary>
        public ITokenBudget? TokenBudget { get; set; }

        /// <summary>
        /// Labels stored in the report and passed to the limiter. Waffle does not interpret them. Default empty.
        /// Not null.
        /// </summary>
        public Dictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.Required(value, "EvaluationRequest.Labels"); }
        }

        /// <summary>
        /// Run id for the report, limiter and journal, or null (the default) to generate one.
        /// Not empty when given.
        /// </summary>
        public string? RunId
        {
            get { return _RunId; }
            set { _RunId = value == null || value.Trim().Length > 0 ? value : throw new WaffleConfigurationException("RunId must not be empty."); }
        }

        /// <summary>
        /// Judges that a run profile may choose by name with the judge setting. Default empty. Checks use Judge where the
        /// profile names none.
        /// Not null.
        /// </summary>
        public Dictionary<string, IJudge> Judges
        {
            get { return _Judges; }
            set { _Judges = Guard.Required(value, "EvaluationRequest.Judges"); }
        }

        /// <summary>
        /// Journal that receives the plan and every finished trial, so that ResumeAsync can continue a stopped run. Null (the
        /// default) keeps none.
        /// </summary>
        public IRunJournal? Journal { get; set; }

        /// <summary>
        /// What to measure when the run profile has a performance step, or null. Whatever it leaves out comes from the run: the
        /// subject, profile, prices, limiter, labels and secret values. Its telemetry properties are not used. Without it, or when the
        /// step fails, the run says so in a warning and keeps its other results. Default null.
        /// </summary>
        public PerformanceRequest? Performance { get; set; }

        /// <summary>
        /// What to run when the run profile has a packs step, or null. Without it, or when the step fails, the run says so in
        /// a warning and keeps its other results. Default null.
        /// </summary>
        public PackStepRequest? Packs { get; set; }

        /// <summary>
        /// Whether MaxTokensTotal, MaxCostUsd and MaxRequests hold for the whole run. When true, the performance and packs
        /// steps get what the cases left over, and a step with nothing left does not run. When false, which is the
        /// default, each step has limits of its own. Limits that a run profile gives in its defaults count like those of the request.
        /// </summary>
        public bool LimitsCoverSteps { get; set; } = false;

        /// <summary>
        /// Why the host leaves out a performance or packs step that the run profile turns on, by step, for example because
        /// nobody allowed the commands of the packs. The step then does not run, and the report gives the reason in a
        /// warning. Reasons read like "it needs an agent", without a full stop. Default empty.
        /// Not null and without blank reasons.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">Null, or a reason is blank.</exception>
        public Dictionary<RunStepEnum, string> SkippedSteps
        {
            get { return _SkippedSteps; }
            set
            {
                Guard.Required(value, "EvaluationRequest.SkippedSteps");
                foreach (string reason in value.Values) if (String.IsNullOrWhiteSpace(reason)) throw new WaffleConfigurationException("EvaluationRequest.SkippedSteps needs a reason for each step.");
                _SkippedSteps = value;
            }
        }

        /// <summary>
        /// How the run is recorded, or null for the defaults. A level or content choice given here replaces the one in the run
        /// profile. The run adds its own secret values, prices and endpoint setting. Used only with a TelemetrySink. Default null.
        /// </summary>
        public TelemetryOptions? Telemetry { get; set; }

        /// <summary>
        /// Where the records of the run go, or null to record nothing. The run closes the sink at its end and does not dispose
        /// it. A sink that fails or is slow never changes a result. Default null.
        /// </summary>
        public ITelemetrySink? TelemetrySink { get; set; }

        /// <summary>
        /// Whether ResumeAsync runs trials again that ended with an error, for example because the endpoint was away. Trials
        /// that were graded or ran out of their own time stay as they are. The extra attempts can raise the scores, so the
        /// report counts them in RepeatedTrials and has a warning. RunAsync ignores it, and it is not part of the
        /// configuration hash. Default false: a resumed run then gives the scores of a run that was never interrupted.
        /// </summary>
        public bool RetryErroredTrials { get; set; } = false;

        /// <summary>
        /// Independent verdicts per rubric check, an odd number from 1 to 15. Null (the default) means 1 unless the profile
        /// says otherwise.
        /// Minimum 1, maximum 15.
        /// </summary>
        public int? Votes
        {
            get { return _Votes; }
            set
            {
                if (value != null && value.Value % 2 == 0) throw new WaffleConfigurationException("Votes must be odd (was " + value.Value.ToString(CultureInfo.InvariantCulture) + ").");
                _Votes = Guard.Setting(value, 1, 15);
            }
        }

        /// <summary>
        /// How votes become one verdict: majority or unanimous. Null (the default) means majority unless the profile says
        /// otherwise.
        /// </summary>
        public string? VotePolicy
        {
            get { return _VotePolicy; }
            set { _VotePolicy = OneOf("votePolicy", value, "VotePolicy"); }
        }

        /// <summary>
        /// Streaming for the subject and the judge. Null (the default) means Off unless the profile says otherwise.
        /// </summary>
        public StreamingModeEnum? Streaming
        {
            get { return _Streaming; }
            set { _Streaming = value == null ? null : Guard.Defined(value.Value); }
        }

        /// <summary>
        /// Longest one request to the subject or the judge may take. Null (the default) uses the subject's own timeout.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? AttemptTimeoutSeconds
        {
            get { return _AttemptTimeoutSeconds; }
            set { _AttemptTimeoutSeconds = Guard.Setting(value, 1, 7200); }
        }

        /// <summary>
        /// Longest wait for the first output of a streamed response. Null (the default) sets no limit.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? FirstOutputTimeoutSeconds
        {
            get { return _FirstOutputTimeoutSeconds; }
            set { _FirstOutputTimeoutSeconds = Guard.Setting(value, 1, 7200); }
        }

        /// <summary>
        /// Longest silence between two parts of a streamed response. Null (the default) sets no limit.
        /// Minimum 1, maximum 7200.
        /// </summary>
        public int? IdleTimeoutSeconds
        {
            get { return _IdleTimeoutSeconds; }
            set { _IdleTimeoutSeconds = Guard.Setting(value, 1, 7200); }
        }

        /// <summary>
        /// Longest one trial may take, with its tool calls and retries but without waiting for a place. Null (the default) sets no
        /// limit.
        /// Minimum 1, maximum 86400.
        /// </summary>
        public int? TrialTimeoutSeconds
        {
            get { return _TrialTimeoutSeconds; }
            set { _TrialTimeoutSeconds = Guard.Setting(value, 1, 86400); }
        }

        /// <summary>
        /// Longest a step may take before the run stops and is marked incomplete. Null (the default) sets no limit.
        /// Minimum 1, maximum 604800.
        /// </summary>
        public int? StepTimeoutSeconds
        {
            get { return _StepTimeoutSeconds; }
            set { _StepTimeoutSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// Longest the run may take before it stops and is marked incomplete. Null (the default) sets no limit.
        /// Minimum 1, maximum 604800.
        /// </summary>
        public int? RunTimeoutSeconds
        {
            get { return _RunTimeoutSeconds; }
            set { _RunTimeoutSeconds = Guard.Setting(value, 1, 604800); }
        }

        /// <summary>
        /// What a trial that reaches its time limit becomes: error or fail. Null (the default) means error unless the profile
        /// says otherwise.
        /// </summary>
        public string? OnTrialTimeout
        {
            get { return _OnTrialTimeout; }
            set { _OnTrialTimeout = OneOf("onTrialTimeout", value, "OnTrialTimeout"); }
        }

        /// <summary>
        /// Wait after each trial before its place goes to the next one, in milliseconds. Null (the default) means 0.
        /// Minimum 0, maximum 600000.
        /// </summary>
        public int? PauseBetweenTrialsMs
        {
            get { return _PauseBetweenTrialsMs; }
            set { _PauseBetweenTrialsMs = Guard.Setting(value, 0, 600000); }
        }

        /// <summary>
        /// Stop cleanly after this many requests, retries included, or null (the default) for no limit. Requests to the judge
        /// count unless LimitsIncludeJudge is false.
        /// Minimum 1.
        /// </summary>
        public long? MaxRequests
        {
            get { return _MaxRequests; }
            set { _MaxRequests = Guard.Setting(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Whether MaxTokensTotal, MaxCostUsd and MaxRequests, and the limits of a run profile, count the judge as well as the
        /// tested model. The judge's cost is counted at its own prices (IJudge.Pricing). With false they count only the tested
        /// model. Default null: what the run profile says, or true.
        /// </summary>
        public bool? LimitsIncludeJudge { get; set; } = null;

        /// <summary>
        /// Whether Dimensions was given. When it was not, the profile's selection applies.
        /// </summary>
        public bool DimensionsGiven
        {
            get { return _DimensionsGiven || _Dimensions.Count != 1 || _Dimensions[0] != DimensionCatalog.DefaultSelection; }
        }

        /// <summary>
        /// The settings given on this request, as opposed to its defaults. Sampling, retries and the request rate describe the
        /// subject and are not returned for judging, where the judge's own options or the profile apply.
        /// </summary>
        /// <param name="step">Step.</param>
        /// <returns>New settings. A null value was not given.</returns>
        public RunSettings ExplicitSettings(RunStepEnum step)
        {
            Guard.Defined(step, nameof(step));
            RunSettings ret = new RunSettings
            {
                AttemptTimeoutSeconds = _AttemptTimeoutSeconds,
                FirstOutputTimeoutSeconds = _FirstOutputTimeoutSeconds,
                IdleTimeoutSeconds = _IdleTimeoutSeconds,
                Streaming = _Streaming?.ToString().ToLowerInvariant()
            };
            if (step == RunStepEnum.Judging)
            {
                ret.Votes = _Votes;
                ret.VotePolicy = _VotePolicy;
                return TelemetrySetup.Explicit(ret, Telemetry, TelemetrySink);
            }
            ret.Seed = Seed;
            ret.Trials = _Trials;
            ret.Variants = _Variants;
            ret.MinCases = _Targets.GivenMinPerDimension;
            ret.MinCasesPerSubDimension = _Targets.GivenMinPerSubDimension;
            ret.MaxVariantsPerTemplate = _Targets.GivenMaxVariantsPerTemplate;
            ret.TrialTimeoutSeconds = _TrialTimeoutSeconds;
            ret.StepTimeoutSeconds = _StepTimeoutSeconds;
            ret.RunTimeoutSeconds = _RunTimeoutSeconds;
            ret.OnTrialTimeout = _OnTrialTimeout;
            ret.Temperature = _Sampling.Temperature;
            ret.TopP = _Sampling.TopP;
            ret.MaxTokens = _Sampling.MaxTokens;
            ret.ReasoningEffort = String.IsNullOrWhiteSpace(_Sampling.ReasoningEffort) ? null : _Sampling.ReasoningEffort;
            ret.SamplingSeed = _Sampling.Seed;
            ret.ToolMode = _ToolMode?.ToString().ToLowerInvariant();
            ret.MaxToolIterations = _MaxToolIterations;
            ret.MaxContextTokens = _MaxContextTokens;
            ret.MaxRetries = _MaxRetries;
            ret.RetryBaseDelayMs = _RetryBaseDelayMs;
            ret.MaxErrorRate = _MaxErrorRate;
            ret.StopAfterIdenticalErrors = _StopAfterIdenticalErrors;
            ret.Concurrency = _Concurrency;
            ret.RequestsPerMinute = _RequestsPerMinute;
            ret.PauseBetweenTrialsMs = _PauseBetweenTrialsMs;
            if (_MaxTokensTotal != null || _MaxCostUsd != null || _MaxRequests != null || LimitsIncludeJudge != null)
            {
                // The settings stop at values far above any real run; a request may ask for more, which means no limit.
                ret.Limits = new RunLimits
                {
                    MaxTokens = _MaxTokensTotal == null ? null : Math.Min(_MaxTokensTotal.Value, 9000000000000000),
                    MaxCostUsd = _MaxCostUsd == null ? null : Math.Min(_MaxCostUsd.Value, 1000000000m),
                    MaxRequests = _MaxRequests == null ? null : Math.Min(_MaxRequests.Value, 9000000000000000),
                    IncludeJudge = LimitsIncludeJudge
                };
            }
            return TelemetrySetup.Explicit(ret, Telemetry, TelemetrySink);
        }

        private static string? OneOf(string setting, string? value, string name)
        {
            string? problem = RunSettingCatalog.Find(setting)!.Validate(value);
            if (problem != null) throw new WaffleConfigurationException(name + " " + problem + ".");
            return value;
        }
    }
}

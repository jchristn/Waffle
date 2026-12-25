namespace Waffle
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Everything a run needs. Validated by WaffleEvaluator before anything is sent.
    /// </summary>
    public class EvaluationRequest
    {
        private List<string> _Dimensions = new List<string> { "quick" };
        private int? _Variants = null;
        private CaseTargets _Targets = new CaseTargets();
        private int _Trials = 3;
        private SamplingSettings _Sampling = new SamplingSettings();
        private int _MaxContextTokens = 32768;
        private int _Concurrency = 4;
        private int? _RequestsPerMinute = null;
        private int _MaxRetries = 4;
        private int _RetryBaseDelayMs = 1000;
        private int _MaxToolIterations = 12;
        private double _MaxErrorRate = 0.05;
        private int _StopAfterIdenticalErrors = 5;
        private long? _MaxTokensTotal = null;
        private decimal? _MaxCostUsd = null;
        private PricingSettings _Pricing = new PricingSettings();
        private List<string> _SuiteDirectories = new List<string>();
        private List<ISuiteSource> _SuiteSources = new List<ISuiteSource>();
        private List<string> _SecretValues = new List<string>();
        private ScoringSettings _Scoring = new ScoringSettings();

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
            set { _Dimensions = Guard.Required(value, "EvaluationRequest.Dimensions"); }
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
            get { return _Trials; }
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
        public ToolModeEnum ToolMode { get; set; } = ToolModeEnum.Auto;

        /// <summary>
        /// Upper bound for long-context cases in estimated tokens, 1024 to 2000000. Default 32768.
        /// Minimum 1024, maximum 2000000.
        /// </summary>
        public int MaxContextTokens
        {
            get { return _MaxContextTokens; }
            set { _MaxContextTokens = Guard.Setting(value, 1024, 2000000); }
        }

        /// <summary>
        /// Trials in flight, 1 to 64. Default 4.
        /// Minimum 1, maximum 64.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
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
            get { return _MaxRetries; }
            set { _MaxRetries = Guard.Setting(value, 0, 20); }
        }

        /// <summary>
        /// Base delay of the exponential backoff in milliseconds, 0 to 60000. Default 1000.
        /// Minimum 0, maximum 60000.
        /// </summary>
        public int RetryBaseDelayMs
        {
            get { return _RetryBaseDelayMs; }
            set { _RetryBaseDelayMs = Guard.Setting(value, 0, 60000); }
        }

        /// <summary>
        /// Tool loop limit per turn, 1 to 100. Default 12.
        /// Minimum 1, maximum 100.
        /// </summary>
        public int MaxToolIterations
        {
            get { return _MaxToolIterations; }
            set { _MaxToolIterations = Guard.Setting(value, 1, 100); }
        }

        /// <summary>
        /// Error rate above which the run is incomplete, 0 to 1. Default 0.05.
        /// Minimum 0, maximum 1.
        /// </summary>
        public double MaxErrorRate
        {
            get { return _MaxErrorRate; }
            set { _MaxErrorRate = Guard.Setting(value, 0, 1); }
        }

        /// <summary>
        /// Stop the run early when this many trials in a row fail with the same error before any trial succeeds (for
        /// example a wrong model name or a missing API key). 0 never stops early. Default 5, range 0 to 1000.
        /// Minimum 0, maximum 1000.
        /// </summary>
        public int StopAfterIdenticalErrors
        {
            get { return _StopAfterIdenticalErrors; }
            set { _StopAfterIdenticalErrors = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// Stop cleanly when total tokens reach this, or null.
        /// Minimum 1.
        /// </summary>
        public long? MaxTokensTotal
        {
            get { return _MaxTokensTotal; }
            set { _MaxTokensTotal = Guard.Setting(value, 1, Int64.MaxValue); }
        }

        /// <summary>
        /// Stop cleanly when estimated cost reaches this, or null. Needs pricing.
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
        public TranscriptRetentionEnum Transcripts { get; set; } = TranscriptRetentionEnum.Failed;

        /// <summary>
        /// Replace the endpoint host with *** in the report.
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
    }
}

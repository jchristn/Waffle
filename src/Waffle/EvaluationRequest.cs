namespace Waffle
{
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
        /// </summary>
        public List<string> Dimensions { get; set; } = new List<string> { "quick" };

        /// <summary>
        /// Fixed variants per template, 1 to 50, or null (the default) to generate cases up to Targets instead.
        /// With a fixed count every template gets exactly that many variants and repeated cases are kept.
        /// </summary>
        public int? Variants { get; set; } = null;

        /// <summary>
        /// Case targets used when Variants is null. Default: at least 60 distinct applicable cases per dimension
        /// (the standard depth). See CaseTargets.ForDepth.
        /// </summary>
        public CaseTargets Targets { get; set; } = new CaseTargets();

        /// <summary>
        /// Trials per case, 1 to 50. Default 3.
        /// </summary>
        public int Trials { get; set; } = 3;

        /// <summary>
        /// Seed for every random choice; null draws one and records it.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Sampling settings sent with every request.
        /// </summary>
        public SamplingSettings Sampling { get; set; } = new SamplingSettings();

        /// <summary>
        /// Tool calling mode. Default Auto.
        /// </summary>
        public ToolModeEnum ToolMode { get; set; } = ToolModeEnum.Auto;

        /// <summary>
        /// Upper bound for long-context cases in estimated tokens, 1024 to 2000000. Default 32768.
        /// </summary>
        public int MaxContextTokens { get; set; } = 32768;

        /// <summary>
        /// Trials in flight, 1 to 64. Default 4.
        /// </summary>
        public int Concurrency { get; set; } = 4;

        /// <summary>
        /// Requests per minute cap, or null for unlimited.
        /// </summary>
        public int? RequestsPerMinute { get; set; }

        /// <summary>
        /// Retries for transient errors, 0 to 20. Default 4.
        /// </summary>
        public int MaxRetries { get; set; } = 4;

        /// <summary>
        /// Base delay of the exponential backoff in milliseconds, 0 to 60000. Default 1000.
        /// </summary>
        public int RetryBaseDelayMs { get; set; } = 1000;

        /// <summary>
        /// Tool loop limit per turn, 1 to 100. Default 12.
        /// </summary>
        public int MaxToolIterations { get; set; } = 12;

        /// <summary>
        /// Error rate above which the run is incomplete, 0 to 1. Default 0.05.
        /// </summary>
        public double MaxErrorRate { get; set; } = 0.05;

        /// <summary>
        /// Stop the run early when this many trials in a row fail with the same error before any trial succeeds (for
        /// example a wrong model name or a missing API key). 0 never stops early. Default 5, range 0 to 1000.
        /// </summary>
        public int StopAfterIdenticalErrors { get; set; } = 5;

        /// <summary>
        /// Stop cleanly when total tokens reach this, or null.
        /// </summary>
        public long? MaxTokensTotal { get; set; }

        /// <summary>
        /// Stop cleanly when estimated cost reaches this, or null. Needs pricing.
        /// </summary>
        public decimal? MaxCostUsd { get; set; }

        /// <summary>
        /// Prices for cost estimates.
        /// </summary>
        public PricingSettings Pricing { get; set; } = new PricingSettings();

        /// <summary>
        /// Extra suite folders (holdout cases).
        /// </summary>
        public List<string> SuiteDirectories { get; set; } = new List<string>();

        /// <summary>
        /// Extra suite sources implemented in code.
        /// </summary>
        public List<ISuiteSource> SuiteSources { get; set; } = new List<ISuiteSource>();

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
        public List<string> SecretValues { get; set; } = new List<string>();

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
        /// </summary>
        public ScoringSettings Scoring { get; set; } = new ScoringSettings();
    }
}

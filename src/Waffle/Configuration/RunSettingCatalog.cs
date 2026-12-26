namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Every setting a run profile can hold: what it means, its range, and the steps and scopes that accept it. The
    /// profile reader, the resolver, the CLI and the server all work from this list. Thread safe.
    /// </summary>
    public static class RunSettingCatalog
    {
        private static readonly List<RunSettingDescriptor> _All = new List<RunSettingDescriptor>();
        private static readonly Dictionary<string, RunSettingDescriptor> _ByName = new Dictionary<string, RunSettingDescriptor>(StringComparer.Ordinal);

        /// <summary>
        /// All settings, in documentation order.
        /// </summary>
        public static IReadOnlyList<RunSettingDescriptor> All
        {
            get { return _All; }
        }

        static RunSettingCatalog()
        {
            Add("seed", "Run", SettingValueTypeEnum.Integer, -2147483648, 2147483647, null, "", true,
                "Case generation seed. Drawn at random when absent.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run },
                new string[] {  },
                s => s.Seed, (s, v) => s.Seed = (int?)v);
            Add("trials", "Iterations", SettingValueTypeEnum.Integer, 1, 50, "3", "trials", true,
                "Times each case or task runs.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.Trials, (s, v) => s.Trials = (int?)v);
            Add("warmupIterations", "Iterations", SettingValueTypeEnum.Integer, 0, 100, "1", "iterations", true,
                "Unmeasured requests sent before a probe is measured.",
                new RunStepEnum[] { RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.WarmupIterations, (s, v) => s.WarmupIterations = (int?)v);
            Add("repetitions", "Iterations", SettingValueTypeEnum.Integer, 1, 10000, "5", "iterations", true,
                "Measured requests per probe and workload.",
                new RunStepEnum[] { RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.Repetitions, (s, v) => s.Repetitions = (int?)v);
            Add("variants", "Cases", SettingValueTypeEnum.Integer, 1, 50, null, "variants", true,
                "Fixed number of variants per template. Replaces the case targets where it is given.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template },
                new string[] {  },
                s => s.Variants, (s, v) => s.Variants = (int?)v);
            Add("minCases", "Cases", SettingValueTypeEnum.Integer, 1, 5000, "60", "cases", true,
                "Distinct applicable cases wanted per dimension.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension },
                new string[] {  },
                s => s.MinCases, (s, v) => s.MinCases = (int?)v);
            Add("minCasesPerSubDimension", "Cases", SettingValueTypeEnum.Integer, 0, 1000, "0", "cases", true,
                "Distinct applicable cases wanted per sub-dimension.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension },
                new string[] {  },
                s => s.MinCasesPerSubDimension, (s, v) => s.MinCasesPerSubDimension = (int?)v);
            Add("maxVariantsPerTemplate", "Cases", SettingValueTypeEnum.Integer, 1, 10000, "500", "variants", true,
                "Most variants a template may be asked for while reaching a target.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template },
                new string[] {  },
                s => s.MaxVariantsPerTemplate, (s, v) => s.MaxVariantsPerTemplate = (int?)v);
            Add("enabled", "Cases", SettingValueTypeEnum.Boolean, null, null, "true", "", true,
                "Whether this part of the run is included.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs, RunStepEnum.Judging },
                new SettingScopeEnum[] { SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.Enabled, (s, v) => s.Enabled = (bool?)v);
            Add("attemptTimeoutSeconds", "Time", SettingValueTypeEnum.Integer, 1, 7200, null, "seconds", true,
                "Longest one request may take. The subject's own timeout applies when absent.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.AttemptTimeoutSeconds, (s, v) => s.AttemptTimeoutSeconds = (int?)v);
            Add("firstOutputTimeoutSeconds", "Time", SettingValueTypeEnum.Integer, 1, 7200, null, "seconds", true,
                "Longest wait for the first output of a streamed response.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.FirstOutputTimeoutSeconds, (s, v) => s.FirstOutputTimeoutSeconds = (int?)v);
            Add("idleTimeoutSeconds", "Time", SettingValueTypeEnum.Integer, 1, 7200, null, "seconds", true,
                "Longest silence between two parts of a streamed response.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.IdleTimeoutSeconds, (s, v) => s.IdleTimeoutSeconds = (int?)v);
            Add("trialTimeoutSeconds", "Time", SettingValueTypeEnum.Integer, 1, 86400, null, "seconds", true,
                "Longest one trial may take, including its tool calls and retries.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.TrialTimeoutSeconds, (s, v) => s.TrialTimeoutSeconds = (int?)v);
            Add("stepTimeoutSeconds", "Time", SettingValueTypeEnum.Integer, 1, 604800, null, "seconds", false,
                "Longest a step may take. The run is marked incomplete when it is reached.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] {  },
                s => s.StepTimeoutSeconds, (s, v) => s.StepTimeoutSeconds = (int?)v);
            Add("runTimeoutSeconds", "Time", SettingValueTypeEnum.Integer, 1, 604800, null, "seconds", false,
                "Longest the run may take. The run is marked incomplete when it is reached.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run },
                new string[] {  },
                s => s.RunTimeoutSeconds, (s, v) => s.RunTimeoutSeconds = (int?)v);
            Add("onTrialTimeout", "Time", SettingValueTypeEnum.Text, null, null, "error", "", true,
                "error records a timed out trial as an error, which counts toward the error rate. fail records it as a failed trial.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] { "error", "fail" },
                s => s.OnTrialTimeout, (s, v) => s.OnTrialTimeout = (string?)v);
            Add("temperature", "Sampling", SettingValueTypeEnum.Number, 0, 2, null, "", true,
                "Sampling temperature. Provider default when absent.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.Temperature, (s, v) => s.Temperature = (double?)v);
            Add("topP", "Sampling", SettingValueTypeEnum.Number, 0, 1, null, "", true,
                "Nucleus sampling. Provider default when absent.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.TopP, (s, v) => s.TopP = (double?)v);
            Add("maxTokens", "Sampling", SettingValueTypeEnum.Integer, 1, 2147483647, null, "tokens", true,
                "Most output tokens per response. Provider default when absent.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.MaxTokens, (s, v) => s.MaxTokens = (int?)v);
            Add("reasoningEffort", "Sampling", SettingValueTypeEnum.Text, null, null, null, "", true,
                "Reasoning effort, passed through to providers that support it.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.ReasoningEffort, (s, v) => s.ReasoningEffort = (string?)v);
            Add("samplingSeed", "Sampling", SettingValueTypeEnum.Integer, -2147483648, 2147483647, null, "", true,
                "Seed sent to providers that support one.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.SamplingSeed, (s, v) => s.SamplingSeed = (int?)v);
            Add("toolMode", "Tools", SettingValueTypeEnum.Text, null, null, "auto", "", true,
                "Whether tools are offered to the subject.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template },
                new string[] { "auto", "native", "off" },
                s => s.ToolMode, (s, v) => s.ToolMode = (string?)v);
            Add("maxToolIterations", "Tools", SettingValueTypeEnum.Integer, 1, 100, "12", "rounds", true,
                "Most rounds of tool calls per turn.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template },
                new string[] {  },
                s => s.MaxToolIterations, (s, v) => s.MaxToolIterations = (int?)v);
            Add("maxContextTokens", "Context", SettingValueTypeEnum.Integer, 1024, 2000000, "32768", "tokens", true,
                "Largest prompt to generate.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.MaxContextTokens, (s, v) => s.MaxContextTokens = (int?)v);
            Add("maxRetries", "Reliability", SettingValueTypeEnum.Integer, 0, 20, "4", "retries", false,
                "Retries of a transient failure.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.MaxRetries, (s, v) => s.MaxRetries = (int?)v);
            Add("retryBaseDelayMs", "Reliability", SettingValueTypeEnum.Integer, 0, 60000, "1000", "ms", false,
                "First retry delay. It doubles for each further retry.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.RetryBaseDelayMs, (s, v) => s.RetryBaseDelayMs = (int?)v);
            Add("maxErrorRate", "Reliability", SettingValueTypeEnum.Number, 0, 1, "0.05", "", false,
                "Error rate above which the run is marked incomplete.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] {  },
                s => s.MaxErrorRate, (s, v) => s.MaxErrorRate = (double?)v);
            Add("stopAfterIdenticalErrors", "Reliability", SettingValueTypeEnum.Integer, 0, 1000, "5", "errors", false,
                "Stop when this many first trials fail with the same error. 0 never stops.",
                new RunStepEnum[] { RunStepEnum.Behavior },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] {  },
                s => s.StopAfterIdenticalErrors, (s, v) => s.StopAfterIdenticalErrors = (int?)v);
            Add("concurrency", "Throughput", SettingValueTypeEnum.Integer, 1, 64, "4", "trials", false,
                "Trials that run at the same time within this scope.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.Concurrency, (s, v) => s.Concurrency = (int?)v);
            Add("requestsPerMinute", "Throughput", SettingValueTypeEnum.Integer, 1, 100000, null, "requests", false,
                "Request rate limit within this scope.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.RequestsPerMinute, (s, v) => s.RequestsPerMinute = (int?)v);
            Add("pauseBetweenTrialsMs", "Throughput", SettingValueTypeEnum.Integer, 0, 600000, "0", "ms", false,
                "Wait after each trial before its place is given to the next.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe, SettingScopeEnum.Pack, SettingScopeEnum.Task },
                new string[] {  },
                s => s.PauseBetweenTrialsMs, (s, v) => s.PauseBetweenTrialsMs = (int?)v);
            Add("judge", "Judging", SettingValueTypeEnum.Text, null, null, null, "", true,
                "Name of the judge to use. The run's main judge when absent.",
                new RunStepEnum[] { RunStepEnum.Judging },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template },
                new string[] {  },
                s => s.Judge, (s, v) => s.Judge = (string?)v);
            Add("votes", "Judging", SettingValueTypeEnum.Integer, 1, 15, "1", "votes", true,
                "Independent verdicts per rubric check. Must be odd.",
                new RunStepEnum[] { RunStepEnum.Judging },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template },
                new string[] {  },
                s => s.Votes, (s, v) => s.Votes = (int?)v);
            Add("votePolicy", "Judging", SettingValueTypeEnum.Text, null, null, "majority", "", true,
                "How votes become one verdict.",
                new RunStepEnum[] { RunStepEnum.Judging },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template },
                new string[] { "majority", "unanimous" },
                s => s.VotePolicy, (s, v) => s.VotePolicy = (string?)v);
            Add("inputTokens", "Performance", SettingValueTypeEnum.IntegerList, 1, 2000000, "4000, 32000", "tokens", true,
                "Input sizes to measure.",
                new RunStepEnum[] { RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.InputTokens, (s, v) => s.InputTokens = (List<int>?)v);
            Add("outputTokens", "Performance", SettingValueTypeEnum.Integer, 1, 100000, "256", "tokens", true,
                "Output tokens to ask for.",
                new RunStepEnum[] { RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.OutputTokens, (s, v) => s.OutputTokens = (int?)v);
            Add("concurrencyLevels", "Performance", SettingValueTypeEnum.IntegerList, 1, 1024, "1, 2, 4", "requests", true,
                "Simultaneous requests to measure in the concurrency probe.",
                new RunStepEnum[] { RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Probe },
                new string[] {  },
                s => s.ConcurrencyLevels, (s, v) => s.ConcurrencyLevels = (List<int>?)v);
            Add("telemetryLevel", "Capture", SettingValueTypeEnum.Text, null, null, "standard", "", false,
                "How much telemetry is recorded.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] { "summary", "standard", "full" },
                s => s.TelemetryLevel, (s, v) => s.TelemetryLevel = (string?)v);
            Add("captureContent", "Capture", SettingValueTypeEnum.Boolean, null, null, null, "", false,
                "Record request and response bodies. On at the full level unless turned off.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension },
                new string[] {  },
                s => s.CaptureContent, (s, v) => s.CaptureContent = (bool?)v);
            Add("streaming", "Capture", SettingValueTypeEnum.Text, null, null, "off", "", true,
                "Ask for streamed responses, which first-output times need.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Judging, RunStepEnum.Performance },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step, SettingScopeEnum.Dimension, SettingScopeEnum.SubDimension, SettingScopeEnum.Template, SettingScopeEnum.Probe },
                new string[] { "off", "auto", "on" },
                s => s.Streaming, (s, v) => s.Streaming = (string?)v);
            Add("limits.maxTokens", "Limits", SettingValueTypeEnum.Integer, 1, 9000000000000000, null, "tokens", false,
                "Most input and output tokens in total.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] { },
                s => s.Limits?.MaxTokens, (s, v) => { if (v == null && s.Limits == null) return; s.Limits ??= new RunLimits(); s.Limits.MaxTokens = (long?)v; });
            Add("limits.maxCostUsd", "Limits", SettingValueTypeEnum.Number, 0, 1000000000, null, "USD", false,
                "Most estimated cost in total. Needs prices.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] { },
                s => s.Limits?.MaxCostUsd, (s, v) => { if (v == null && s.Limits == null) return; s.Limits ??= new RunLimits(); s.Limits.MaxCostUsd = (decimal?)v; });
            Add("limits.maxRequests", "Limits", SettingValueTypeEnum.Integer, 1, 9000000000000000, null, "requests", false,
                "Most requests in total, retries included.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Performance, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] { },
                s => s.Limits?.MaxRequests, (s, v) => { if (v == null && s.Limits == null) return; s.Limits ??= new RunLimits(); s.Limits.MaxRequests = (long?)v; });
            Add("limits.includeJudge", "Limits", SettingValueTypeEnum.Boolean, null, null, "true", "", false,
                "Whether the limits count the judge too, its cost at its own prices.",
                new RunStepEnum[] { RunStepEnum.Behavior, RunStepEnum.Packs },
                new SettingScopeEnum[] { SettingScopeEnum.Run, SettingScopeEnum.Step },
                new string[] { },
                s => s.Limits?.IncludeJudge, (s, v) => { if (v == null && s.Limits == null) return; s.Limits ??= new RunLimits(); s.Limits.IncludeJudge = (bool?)v; });
        }

        /// <summary>
        /// Find a setting by its JSON name, for example trials or limits.maxTokens.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Descriptor, or null.</returns>
        public static RunSettingDescriptor? Find(string? name)
        {
            RunSettingDescriptor? d;
            return name != null && _ByName.TryGetValue(name, out d) ? d : null;
        }

        /// <summary>
        /// Return a value that is valid for a setting.
        /// </summary>
        internal static object? Checked(string name, object? value)
        {
            if (value == null) return null;
            RunSettingDescriptor d = Find(name) ?? throw new ArgumentException("Unknown setting " + name + ".", nameof(name));
            string? problem = d.Validate(value);
            if (problem != null) throw new ArgumentOutOfRangeException(name, name + " " + problem + ".");
            return value is List<int> list ? new List<int>(list) : value;
        }

        private static void Add(string name, string group, SettingValueTypeEnum type, double? min, double? max, string? defaultText, string unit, bool affectsResults,
            string description, RunStepEnum[] steps, SettingScopeEnum[] scopes, string[] allowed, Func<RunSettings, object?> get, Action<RunSettings, object?> set)
        {
            RunSettingDescriptor d = new RunSettingDescriptor(name, group, type, min, max, defaultText, unit, affectsResults, description, steps, scopes, allowed, get, set);
            _All.Add(d);
            _ByName[name] = d;
        }
    }
}

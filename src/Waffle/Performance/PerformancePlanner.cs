namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;

    /// <summary>
    /// Turns a performance request into workloads. Thread safe (stateless).
    /// </summary>
    internal static class PerformancePlanner
    {
        internal static PerformancePlan Plan(PerformanceRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (request.Subject == null) throw new WaffleConfigurationException("PerformanceRequest.Subject is required.");
            request.TimeoutSuggestions.Validate();
            CheckProfile(request.Profile);

            PerformancePlan plan = new PerformancePlan { StepSettings = Resolve(request, null) };
            if (plan.StepSettings.Values.Limits?.MaxCostUsd != null && request.Pricing.InputPerMillionTokens == null && request.Pricing.OutputPerMillionTokens == null)
                throw new WaffleConfigurationException("limits.maxCostUsd needs prices (PricingSettings) to estimate cost.");
            foreach (string probe in PerformanceProbes.All)
            {
                ResolvedSettings settings = Resolve(request, probe);
                if (!Selected(request, probe, settings)) continue;
                plan.Probes[probe] = settings;
                if (probe != PerformanceProbes.ContextWindow) AddWorkloads(plan.Workloads, probe, settings);
            }
            foreach (PlannedWorkload w in plan.Workloads.Where(w => w.SkipReason == null && w.Concurrency > request.MaxConcurrency))
                w.Skip(PerformanceMessages.AboveConcurrency(w.Concurrency, request.MaxConcurrency!.Value));
            if (plan.Probes.Count < 1) throw new WaffleConfigurationException("Every selected performance probe is disabled.");
            plan.EstimatedCostUsd = RunBudget.Cost(plan.EstimatedInputTokens, plan.EstimatedOutputTokens, request.Pricing.InputPerMillionTokens, request.Pricing.OutputPerMillionTokens);
            plan.Warnings = BudgetOutlook.Warnings(new List<BudgetCap> { new BudgetCap("", plan.StepSettings.Values.Limits ?? new RunLimits()) }, new EvaluationPlan { EstimatedRequests = plan.Requests, EstimatedInputTokens = plan.EstimatedInputTokens, EstimatedOutputTokens = plan.EstimatedOutputTokens, EstimatedCostUsd = plan.EstimatedCostUsd });
            return plan;
        }

        private static void CheckProfile(RunProfile? profile)
        {
            StepProfile? step;
            Dictionary<string, RunSettings>? probes;
            if (profile == null || !profile.Steps.TryGetValue(RunStepEnum.Performance, out step) || step == null) return;
            if (!step.Scopes.TryGetValue(SettingScopeEnum.Probe, out probes) || probes == null) return;
            foreach (string name in probes.Keys)
                if (!PerformanceProbes.IsKnown(name))
                    throw new WaffleConfigurationException("steps.performance.probes." + name + " is not a probe. Probes: " + String.Join(", ", PerformanceProbes.All) + ".");
        }

        private static ResolvedSettings Resolve(PerformanceRequest request, string? probe)
        {
            List<SettingScopeRef>? scopes = probe == null ? null : new List<SettingScopeRef> { new SettingScopeRef(SettingScopeEnum.Probe, probe) };
            ResolvedSettings ret = RunProfileResolver.Resolve(request.Profile, request.Settings, RunStepEnum.Performance, scopes);
            // First-output times need a stream, so this step asks for one unless told otherwise.
            if (Origin(ret, "streaming") == SettingScopeEnum.Default) ret.Values.Streaming = "auto";
            return ret;
        }

        private static bool Selected(PerformanceRequest request, string probe, ResolvedSettings settings)
        {
            if (settings.Values.Enabled == false) return false;
            if (request.Probes != null) return request.Probes.Contains(probe, StringComparer.Ordinal);
            return PerformanceProbes.Default.Contains(probe, StringComparer.Ordinal) || Origin(settings, "enabled") == SettingScopeEnum.Probe;
        }

        private static SettingScopeEnum Origin(ResolvedSettings settings, string name)
        {
            SettingOrigin? origin;
            return settings.Origins.TryGetValue(name, out origin) ? origin.Scope : SettingScopeEnum.Default;
        }

        private static void AddWorkloads(List<PlannedWorkload> to, string probe, ResolvedSettings settings)
        {
            List<int> sizes = (settings.Values.InputTokens ?? throw new InvalidOperationException("inputTokens has no default.")).Distinct().OrderBy(s => s).ToList();
            switch (probe)
            {
                case PerformanceProbes.InputScaling:
                    foreach (int size in sizes) to.Add(Workload(probe, probe + "/" + Text(size), size, Clients(settings), settings));
                    break;
                case PerformanceProbes.Concurrency:
                    foreach (int level in (settings.Values.ConcurrencyLevels ?? throw new InvalidOperationException("concurrencyLevels has no default.")).Distinct().OrderBy(l => l))
                        to.Add(Workload(probe, probe + "/" + Text(level), sizes[0], level, settings));
                    break;
                case PerformanceProbes.Cached:
                    to.Add(Workload(probe, probe + "/cold", sizes[0], Clients(settings), settings));
                    PlannedWorkload warm = Workload(probe, probe + "/warm", sizes[0], Clients(settings), settings);
                    warm.SharedPrompt = true;
                    // Something has to fill the cache before it can be measured.
                    warm.WarmupIterations = Math.Max(warm.WarmupIterations, 1);
                    to.Add(warm);
                    break;
                default:
                    to.Add(Workload(probe, probe + "/" + Text(sizes[0]), sizes[0], Clients(settings), settings));
                    break;
            }
        }

        private static PlannedWorkload Workload(string probe, string name, int inputTokens, int concurrency, ResolvedSettings settings)
        {
            RunSettings v = settings.Values;
            PlannedWorkload ret = new PlannedWorkload
            {
                Probe = probe,
                Name = name,
                InputTokens = inputTokens,
                OutputTokens = Math.Min(v.OutputTokens ?? 256, v.MaxTokens ?? Int32.MaxValue),
                Concurrency = concurrency,
                WarmupIterations = v.WarmupIterations ?? 1,
                Repetitions = v.Repetitions ?? 5,
                Settings = settings
            };
            long needed = (long)ret.InputTokens + ret.OutputTokens;
            if (Origin(settings, "maxContextTokens") != SettingScopeEnum.Default && needed > v.MaxContextTokens)
                ret.Skip(PerformanceMessages.AboveSetting(needed, v.MaxContextTokens!.Value));
            return ret;
        }

        private static int Clients(ResolvedSettings settings)
        {
            // The run-wide concurrency describes behavior trials. Measurements run one at a time unless this step or
            // probe says otherwise.
            SettingScopeEnum origin = Origin(settings, "concurrency");
            return origin == SettingScopeEnum.Step || origin == SettingScopeEnum.Probe ? settings.Values.Concurrency ?? 1 : 1;
        }

        internal static string Text(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}

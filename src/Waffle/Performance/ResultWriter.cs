namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Configuration;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Works out the parts of a performance result that follow from its samples. Thread safe (stateless).
    /// </summary>
    internal static class ResultWriter
    {
        private const double _NotableSizeDifference = 0.25;

        internal static string? Endpoint(string? endpoint, bool redact)
        {
            Uri? uri;
            if (endpoint == null || !Uri.TryCreate(endpoint, UriKind.Absolute, out uri)) return redact ? ReportRedactor.RedactEndpoint(endpoint) : endpoint;
            // Leaves out user info and the query, which can hold credentials. RedactEndpoint alone keeps the query.
            string plain = uri.GetComponents(UriComponents.SchemeAndServer | UriComponents.Path, UriFormat.UriEscaped).TrimEnd('/');
            return redact ? ReportRedactor.RedactEndpoint(plain) : plain;
        }

        internal static List<PerformanceSettingValue> Settings(PerformancePlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);
            List<PerformanceSettingValue> ret = new List<PerformanceSettingValue>();
            foreach (KeyValuePair<string, ResolvedSettings> p in plan.Probes)
            {
                foreach (RunSettingDescriptor d in RunSettingCatalog.All)
                {
                    SettingOrigin? origin;
                    object? value = d.Get(p.Value.Values);
                    if (value == null || !p.Value.Origins.TryGetValue(d.Name, out origin)) continue;
                    ret.Add(new PerformanceSettingValue { Probe = p.Key, Name = d.Name, Value = RunSettingDescriptor.Format(value), Origin = origin.ToString() });
                }
            }
            return ret;
        }

        internal static ContextWindowResult Context(ResolvedSettings settings, ContextWindowReport report)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(report);
            int configured = settings.Values.MaxContextTokens ?? 0;
            ContextWindowFinding? found = report.Effective();
            ContextWindowResult ret = new ContextWindowResult
            {
                ConfiguredTokens = configured,
                ConfiguredOrigin = settings.Origins["maxContextTokens"].ToString(),
                Findings = report.Findings,
                Reason = found == null ? report.Reason ?? "the endpoint does not report a context size" : null
            };
            if (found == null) return ret;
            ret.ReportedTokens = found.Tokens;
            ret.ReportedKind = found.Kind;
            ret.ReportedSource = found.Source;
            ret.Comparison = found.Tokens == configured ? ContextComparisonEnum.Equal : found.Tokens < configured ? ContextComparisonEnum.ReportedSmaller : ContextComparisonEnum.ReportedLarger;
            return ret;
        }

        /// <summary>
        /// Fill completeness, cache benefit, timeout suggestions and warnings.
        /// </summary>
        internal static void Conclude(PerformanceResult result, string? stopReason, TimeoutSuggestionSettings timeouts)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(timeouts);
            if (stopReason != null) result.IncompleteReasons.Add(stopReason);
            foreach (PerformanceWorkload w in result.Workloads.Where(w => w.IncompleteReason != null && w.IncompleteReason != stopReason))
                result.IncompleteReasons.Add(w.Name + ": " + w.IncompleteReason);
            if (result.Workloads.Count > 0 && result.Workloads.All(w => w.SkipReason != null)) result.IncompleteReasons.Add("every workload was skipped");
            result.Complete = result.IncompleteReasons.Count < 1;
            result.Cache = Cache(result);
            List<PerformanceSample> good = result.Samples.Where(s => s.Succeeded && !s.Warmup).ToList();
            result.Timeouts = Timeouts(good, timeouts);
            Warn(result, good);
        }

        private static CacheBenefit? Cache(PerformanceResult result)
        {
            PerformanceWorkload? cold = result.Workloads.FirstOrDefault(w => w.Probe == PerformanceProbes.Cached && !w.SharedPrompt);
            PerformanceWorkload? warm = result.Workloads.FirstOrDefault(w => w.Probe == PerformanceProbes.Cached && w.SharedPrompt);
            if (cold == null || warm == null) return null;
            bool streamed = cold.FirstOutput.Count > 0 && warm.FirstOutput.Count > 0;
            CacheBenefit ret = new CacheBenefit
            {
                InputTokens = cold.TargetInputTokens,
                Basis = streamed ? "first output" : "total time",
                ColdMedianMs = streamed ? cold.FirstOutput.Median : cold.Total.Median,
                WarmMedianMs = streamed ? warm.FirstOutput.Median : warm.Total.Median
            };
            if (ret.ColdMedianMs == null) ret.Missing["coldMedianMs"] = cold.Total.Missing["median"];
            if (ret.WarmMedianMs == null) ret.Missing["warmMedianMs"] = warm.Total.Missing["median"];
            if (ret.ColdMedianMs != null && ret.WarmMedianMs != null) ret.SavedMs = ret.ColdMedianMs - ret.WarmMedianMs;
            else ret.Missing["savedMs"] = "a median is missing";
            if (ret.SavedMs != null && ret.ColdMedianMs > 0) ret.Ratio = ret.WarmMedianMs / ret.ColdMedianMs;
            else ret.Missing["ratio"] = "a median is missing";
            List<double> cached = result.Samples.Where(s => s.Workload == warm.Name && s.Succeeded && !s.Warmup && s.CachedInputTokens != null).Select(s => (double)s.CachedInputTokens!.Value).OrderBy(v => v).ToList();
            if (cached.Count > 0) ret.MedianCachedInputTokens = PerformanceMath.Median(cached);
            else ret.Missing["medianCachedInputTokens"] = "not reported by the endpoint";
            return ret;
        }

        private static TimeoutSuggestion Timeouts(List<PerformanceSample> good, TimeoutSuggestionSettings settings)
        {
            if (good.Count < 1) return new TimeoutSuggestion { Settings = settings.Clone(), Reason = "no measured request succeeded" };
            double first = good.Max(s => s.FirstOutputMs ?? s.TotalMs ?? 0);
            // Without a rate after first output, the rate over the whole request is the cautious substitute.
            PerformanceSample? slowest = good.Where(s => Rate(s) != null).OrderBy(s => Rate(s)).FirstOrDefault();
            TimeoutSuggestion ret = TimeoutAdvisor.Suggest(first, slowest == null ? null : Rate(slowest), settings);
            ret.Samples = good.Count;
            ret.FirstOutputFromTotal = good.Any(s => s.FirstOutputMs == null);
            ret.RateEstimated = slowest != null && slowest.OutputTokensSource == TokenCountSourceEnum.Estimated;
            return ret;
        }

        private static double? Rate(PerformanceSample s)
        {
            return s.OutputTokensPerSecond ?? s.EndToEndTokensPerSecond;
        }

        private static void Warn(PerformanceResult result, List<PerformanceSample> good)
        {
            foreach (PerformanceWorkload w in result.Workloads.Where(w => w.SkipReason != null)) result.Warnings.Add(w.Name + " was skipped: it " + w.SkipReason + ".");
            if (result.ContextWindow != null && result.ContextWindow.Comparison == ContextComparisonEnum.ReportedSmaller)
                result.Warnings.Add("The endpoint reports a context of " + PerformancePlanner.Text(result.ContextWindow.ReportedTokens ?? 0) + " tokens, less than the configured "
                    + PerformancePlanner.Text(result.ContextWindow.ConfiguredTokens) + ". Longer prompts may fail or be cut.");
            if (good.Count > 0 && good.All(s => s.FirstOutputMs == null)) result.Warnings.Add("No first-output times: " + good[0].Missing["firstOutputMs"] + ".");
            if (good.Any(s => s.OutputTokensSource == TokenCountSourceEnum.Estimated)) result.Warnings.Add("The endpoint did not report output tokens for every request, so some rates rest on estimates.");
            foreach (PerformanceWorkload w in result.Workloads.Where(w => w.InputTokens.Median != null && !w.InputTokens.Estimated && w.TargetInputTokens > 0))
            {
                double actual = w.InputTokens.Median!.Value;
                if (Math.Abs(actual - w.TargetInputTokens) / w.TargetInputTokens > _NotableSizeDifference)
                    result.Warnings.Add(w.Name + " aimed for " + PerformancePlanner.Text(w.TargetInputTokens) + " input tokens; the endpoint counted " + PerformancePlanner.Text((long)Math.Round(actual)) + ".");
            }
            if (result.Samples.Any(s => s.Failure == SubjectFailureEnum.Timeout || s.Failure == SubjectFailureEnum.FirstOutputTimeout || s.Failure == SubjectFailureEnum.IdleTimeout))
                result.Warnings.Add("Some requests timed out. They are not part of the timeout suggestions, which may therefore be too short.");
        }
    }
}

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
            return redact ? ReportRedactor.RedactEndpoint(endpoint) : ReportRedactor.RemoveCredentials(endpoint);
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

        internal static ContextWindowResult Context(ResolvedSettings settings, ContextWindowReport report, List<ReportMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(messages);
            int configured = settings.Values.MaxContextTokens ?? 0;
            ContextWindowFinding? found = report.Effective();
            ReportMessage? why = report.Reason == null ? PerformanceMessages.ContextNotReported(null) : report.Message;
            ContextWindowResult ret = new ContextWindowResult
            {
                ConfiguredTokens = configured,
                ConfiguredOrigin = settings.Origins["maxContextTokens"].ToString(),
                Findings = report.Findings,
                Reason = found == null ? report.Reason ?? why!.Text : null
            };
            if (found == null)
            {
                if (why != null) messages.Add(why);
                return ret;
            }
            ret.ReportedTokens = found.Tokens;
            ret.ReportedKind = found.Kind;
            ret.ReportedSource = found.Source;
            ret.Comparison = found.Tokens == configured ? ContextComparisonEnum.Equal : found.Tokens < configured ? ContextComparisonEnum.ReportedSmaller : ContextComparisonEnum.ReportedLarger;
            return ret;
        }

        /// <summary>
        /// Fill completeness, cache benefit, timeout suggestions and warnings.
        /// </summary>
        internal static void Conclude(PerformanceResult result, ReportMessage? stop, TimeoutSuggestionSettings timeouts, List<ReportMessage> messages)
        {
            ArgumentNullException.ThrowIfNull(result);
            ArgumentNullException.ThrowIfNull(timeouts);
            ArgumentNullException.ThrowIfNull(messages);
            if (stop != null) Add(result.IncompleteReasons, stop, messages);
            foreach (PerformanceWorkload w in result.Workloads.Where(w => w.IncompleteReason != null && w.IncompleteReason != stop?.Text))
                Add(result.IncompleteReasons, w.Name, w.IncompleteReason!, ": ", "", messages);
            if (result.Workloads.Count > 0 && result.Workloads.All(w => w.SkipReason != null)) Add(result.IncompleteReasons, PerformanceMessages.AllSkipped(), messages);
            result.Complete = result.IncompleteReasons.Count < 1;
            result.Cache = Cache(result);
            List<PerformanceSample> good = result.Samples.Where(s => s.Succeeded && !s.Warmup).ToList();
            result.Timeouts = Timeouts(good, timeouts);
            if (good.Count < 1) messages.Add(PerformanceMessages.NoTimeouts());
            Warn(result, good, messages);
        }

        private static void Add(List<string> to, ReportMessage message, List<ReportMessage> messages)
        {
            to.Add(message.Text);
            messages.Add(message);
        }

        // A sentence that names the workload, with the code of the reason when it has one.
        private static void Add(List<string> to, string workload, string reason, string before, string after, List<ReportMessage> messages)
        {
            ReportMessage? known = messages.FirstOrDefault(m => m.Text == reason);
            if (known == null) to.Add(workload + before + reason + after);
            else Add(to, PerformanceMessages.For(workload, known, before, after), messages);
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
            if (good.Count < 1) return new TimeoutSuggestion { Settings = settings.Clone(), Reason = PerformanceMessages.NoTimeouts().Text };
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

        private static void Warn(PerformanceResult result, List<PerformanceSample> good, List<ReportMessage> messages)
        {
            foreach (PerformanceWorkload w in result.Workloads.Where(w => w.SkipReason != null)) Add(result.Warnings, w.Name, w.SkipReason!, " was skipped: it ", ".", messages);
            if (result.ContextWindow != null && result.ContextWindow.Comparison == ContextComparisonEnum.ReportedSmaller)
                Add(result.Warnings, PerformanceMessages.ContextReportedSmaller(result.ContextWindow.ReportedTokens ?? 0, result.ContextWindow.ConfiguredTokens), messages);
            if (good.Count > 0 && good.All(s => s.FirstOutputMs == null)) result.Warnings.Add("No first-output times: " + good[0].Missing["firstOutputMs"] + ".");
            if (good.Any(s => s.OutputTokensSource == TokenCountSourceEnum.Estimated)) result.Warnings.Add("The endpoint did not report output tokens for every request, so some rates rest on estimates.");
            foreach (PerformanceWorkload w in result.Workloads.Where(w => w.InputTokens.Median != null && !w.InputTokens.Estimated && w.TargetInputTokens > 0))
            {
                double actual = w.InputTokens.Median!.Value;
                if (Math.Abs(actual - w.TargetInputTokens) / w.TargetInputTokens > _NotableSizeDifference)
                    result.Warnings.Add(w.Name + " aimed for " + PerformancePlanner.Text(w.TargetInputTokens) + " input tokens; the endpoint counted " + PerformancePlanner.Text((long)Math.Round(actual)) + ".");
            }
            if (result.Samples.Any(s => s.Failure == SubjectFailureEnum.Timeout || s.Failure == SubjectFailureEnum.FirstOutputTimeout || s.Failure == SubjectFailureEnum.IdleTimeout))
                Add(result.Warnings, PerformanceMessages.TimeoutsMaybeShort(), messages);
        }
    }
}

namespace Waffle.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Turns the samples of a workload into statistics. Thread safe (stateless).
    /// </summary>
    internal static class WorkloadSummarizer
    {
        // Shorter waits change the rates by less than the measurement varies.
        private const double _HeldShare = 0.01;

        /// <summary>
        /// Fill the counts and statistics of a workload.
        /// </summary>
        /// <param name="to">Workload with its identity and reasons set.</param>
        /// <param name="samples">Samples of the workload, warm-up included.</param>
        /// <param name="paced">Whether a rate limit or pause held requests back.</param>
        /// <param name="heldMs">Time in which other work held the place of the next request.</param>
        /// <returns>Whether the waits for other work took the rates away.</returns>
        internal static bool Fill(PerformanceWorkload to, IReadOnlyList<PerformanceSample> samples, bool paced, double heldMs)
        {
            ArgumentNullException.ThrowIfNull(to);
            ArgumentNullException.ThrowIfNull(samples);
            List<PerformanceSample> measured = samples.Where(s => !s.Warmup).ToList();
            List<PerformanceSample> good = measured.Where(s => s.Succeeded).ToList();
            to.WarmupRequests = samples.Count - measured.Count;
            to.Requests = measured.Count;
            to.Succeeded = good.Count;
            to.Failed = measured.Count - good.Count;
            to.Retries = measured.Count(s => s.Retried);
            foreach (IGrouping<string, PerformanceSample> g in measured.Where(s => !s.Succeeded).GroupBy(s => (s.Failure ?? Waffle.Subjects.SubjectFailureEnum.Unknown).ToString()).OrderBy(g => g.Key, StringComparer.Ordinal))
                to.Failures[g.Key] = g.Count();

            string none = to.SkipReason != null ? "the workload was skipped" : measured.Count < 1 ? "no measured request was sent" : "no request succeeded";
            to.Headers = Metric(good, "ms", "headersMs", s => s.HeadersMs, false, none);
            to.FirstByte = Metric(good, "ms", "firstByteMs", s => s.FirstByteMs, false, none);
            to.FirstOutput = Metric(good, "ms", "firstOutputMs", s => s.FirstOutputMs, false, none);
            to.LastOutput = Metric(good, "ms", "lastOutputMs", s => s.LastOutputMs, false, none);
            to.Total = Metric(good, "ms", "totalMs", s => s.TotalMs, false, none);
            to.OutputRate = Metric(good, "tokens/s", "outputTokensPerSecond", s => s.OutputTokensPerSecond, true, none);
            to.EndToEndRate = Metric(good, "tokens/s", "endToEndTokensPerSecond", s => s.EndToEndTokensPerSecond, true, none);
            to.OutputTokens = Metric(good, "tokens", "outputTokens", s => s.OutputTokens, true, none);
            to.InputTokens = Metric(good, "tokens", "inputTokens", s => s.InputTokens, false, none);
            to.InputTokens.Estimated = good.Any(s => s.InputTokensSource == TokenCountSourceEnum.Estimated);
            return Together(to, measured, good, paced, heldMs, none);
        }

        private static MetricStatistics Metric(List<PerformanceSample> good, string unit, string name, Func<PerformanceSample, double?> value, bool fromOutputTokens, string none)
        {
            List<PerformanceSample> with = good.Where(s => value(s) != null).ToList();
            string reason = none;
            if (good.Count > 0 && with.Count < 1)
            {
                reason = good.Select(s => Reason(s, name)).GroupBy(r => r).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).First().Key;
            }
            bool estimated = fromOutputTokens && with.Any(s => s.OutputTokensSource == TokenCountSourceEnum.Estimated);
            return PerformanceMath.Summarize(with.Select(s => value(s)!.Value), unit, estimated, reason);
        }

        private static string Reason(PerformanceSample sample, string name)
        {
            string? reason;
            return sample.Missing.TryGetValue(name, out reason) ? reason : "not measured";
        }

        private static bool Together(PerformanceWorkload to, List<PerformanceSample> measured, List<PerformanceSample> good, bool paced, double heldMs, string none)
        {
            if (measured.Count < 1)
            {
                foreach (string name in new string[] { "failureRate", "durationMs", "requestsPerSecond", "totalOutputTokensPerSecond" }) to.Missing[name] = none;
                return false;
            }
            to.FailureRate = (double)to.Failed / measured.Count;
            double duration = measured.Max(s => s.EndOffsetMs) - measured.Min(s => s.StartOffsetMs);
            to.DurationMs = duration;
            to.PeakInFlight = Peak(measured);
            string? reason = null;
            bool held = false;
            if (to.Probe != PerformanceProbes.Concurrency) reason = "measured only by the concurrency probe";
            else if (good.Count < 1) reason = none;
            else if (paced) reason = "a rate limit or pause held requests back";
            else if (heldMs > duration * _HeldShare)
            {
                held = true;
                reason = "requests waited for other work on the host";
            }
            else if (duration <= 0) reason = "the workload took no measurable time";
            if (reason != null)
            {
                to.Missing["requestsPerSecond"] = reason;
                to.Missing["totalOutputTokensPerSecond"] = reason;
                return held;
            }
            to.RequestsPerSecond = good.Count / (duration / 1000.0);
            to.TotalOutputTokensPerSecond = good.Sum(s => (double)(s.OutputTokens ?? 0)) / (duration / 1000.0);
            to.TokensEstimated = good.Any(s => s.OutputTokensSource == TokenCountSourceEnum.Estimated);
            return false;
        }

        private static int Peak(List<PerformanceSample> samples)
        {
            List<double> starts = samples.Select(s => s.StartOffsetMs).OrderBy(v => v).ToList();
            List<double> ends = samples.Select(s => s.EndOffsetMs).OrderBy(v => v).ToList();
            int peak = 0;
            int ended = 0;
            for (int i = 0; i < starts.Count; i++)
            {
                while (ended < ends.Count && ends[ended] <= starts[i]) ended++;
                peak = Math.Max(peak, i + 1 - ended);
            }
            return peak;
        }
    }
}

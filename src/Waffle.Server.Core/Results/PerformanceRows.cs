namespace Waffle.Server.Core.Results
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using PerformanceSample = Waffle.Server.Core.Models.PerformanceSample;
    using StepSample = Waffle.Performance.PerformanceSample;

    /// <summary>
    /// Turns the result of a performance step into rows. Thread safe (stateless).
    /// </summary>
    public static class PerformanceRows
    {
        private const string _NoResponse = "noResponse";
        private const string _NotMeasured = "notMeasuredBySubject";

        /// <summary>
        /// Name of a probe as the server writes it, for example <c>inputScaling</c> for <c>input-scaling</c>.
        /// </summary>
        /// <param name="probe">Name in a report or trace, or null.</param>
        /// <returns>Name, or <c>unknown</c> when there is none.</returns>
        public static string Probe(string? probe)
        {
            if (String.IsNullOrWhiteSpace(probe)) return "unknown";
            string[] words = probe.Split('-', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (words.Length < 1) return "unknown";
            return Cut(words[0] + String.Concat(words.Skip(1).Select(w => Char.ToUpperInvariant(w[0]) + w.Substring(1))), 64);
        }

        /// <summary>
        /// One row for each timed request.
        /// </summary>
        /// <param name="run">Run. Error texts are left out when it keeps no content. Not null.</param>
        /// <param name="result">Result. Not null.</param>
        /// <returns>Rows.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static List<PerformanceSample> Samples(Run run, PerformanceResult result)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(result, nameof(result));
            List<PerformanceSample> ret = new List<PerformanceSample>();
            foreach (StepSample s in result.Samples)
            {
                ret.Add(new PerformanceSample
                {
                    TenantId = run.TenantId, RunId = run.Id, Position = ret.Count, Probe = Probe(s.Probe), Workload = Name(s.Workload), Warmup = s.Warmup, Concurrency = s.Concurrency, TargetInputTokens = s.TargetInputTokens,
                    InputTokens = s.InputTokens, OutputTokens = s.OutputTokens, TokensSource = s.OutputTokens == null || s.OutputTokensSource == null ? null : ServerJson.EnumText(s.OutputTokensSource.Value),
                    HeadersMs = Finite(s.HeadersMs), FirstByteMs = Finite(s.FirstByteMs), FirstOutputMs = Finite(s.FirstOutputMs), LastOutputMs = Finite(s.LastOutputMs), TotalMs = Finite(s.TotalMs),
                    OutputTokensPerSecond = Finite(s.OutputTokensPerSecond), EndToEndTokensPerSecond = Finite(s.EndToEndTokensPerSecond), Status = s.Succeeded ? "succeeded" : "failed",
                    Error = run.CaptureContent && !String.IsNullOrEmpty(s.Error) ? Cut(s.Error, 2000) : null, Missing = Missing(s)
                });
            }
            return ret;
        }

        /// <summary>
        /// One row for each measurement of each workload that has values.
        /// </summary>
        /// <param name="run">Run. Not null.</param>
        /// <param name="result">Result. Not null.</param>
        /// <returns>Rows.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static List<PerformanceSummary> Summaries(Run run, PerformanceResult result)
        {
            Require.NotNull(run, nameof(run));
            Require.NotNull(result, nameof(result));
            List<PerformanceSummary> ret = new List<PerformanceSummary>();
            foreach (PerformanceWorkload w in result.Workloads)
            {
                Dictionary<string, MetricStatistics> metrics = new Dictionary<string, MetricStatistics>
                {
                    { "headersMs", w.Headers }, { "firstByteMs", w.FirstByte }, { "firstOutputMs", w.FirstOutput }, { "lastOutputMs", w.LastOutput }, { "totalMs", w.Total },
                    { "outputTokensPerSecond", w.OutputRate }, { "endToEndTokensPerSecond", w.EndToEndRate }, { "inputTokens", w.InputTokens }, { "outputTokens", w.OutputTokens }
                };
                foreach (KeyValuePair<string, MetricStatistics> metric in metrics.Where(m => m.Value.Count > 0))
                {
                    MetricStatistics m = metric.Value;
                    ret.Add(new PerformanceSummary
                    {
                        TenantId = run.TenantId, RunId = run.Id, Position = ret.Count, Probe = Probe(w.Probe), Workload = Name(w.Name), Metric = metric.Key, Unit = String.IsNullOrWhiteSpace(m.Unit) ? null : Cut(m.Unit, 32),
                        Concurrency = w.Concurrency, SampleCount = m.Count, FailureCount = w.Failed, Minimum = Finite(m.Minimum), Median = Finite(m.Median), Mean = Finite(m.Mean), Maximum = Finite(m.Maximum),
                        StandardDeviation = Finite(m.StandardDeviation), P95 = Finite(m.P95), P99 = Finite(m.P99)
                    });
                }
            }
            return ret;
        }

        /// <summary>
        /// What a result says besides its samples and statistics.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <param name="content">Whether the reader may see error texts. They have to be removed already when not.</param>
        /// <returns>Overview.</returns>
        /// <exception cref="ArgumentNullException">result is null.</exception>
        public static RunPerformance Overview(PerformanceResult result, bool content)
        {
            Require.NotNull(result, nameof(result));
            ContextWindowResult? context = result.ContextWindow;
            return new RunPerformance
            {
                Measured = true, Complete = result.Complete, IncompleteReasons = result.IncompleteReasons.Take(100).ToList(), Warnings = result.Warnings.Take(100).ToList(), Messages = RunMessage.From(result.Messages, Sentences(result)), StartedUtc = result.StartedUtc, DurationMs = result.DurationMs,
                Requests = result.Usage.Requests, InputTokens = result.Usage.InputTokens, OutputTokens = result.Usage.OutputTokens, TokensEstimated = result.Usage.Estimated, EstimatedCostUsd = result.Usage.CostUsd,
                RequestTimeoutSeconds = result.Timeouts.RequestSeconds, InactivityTimeoutSeconds = result.Timeouts.InactivitySeconds, StallTimeoutSeconds = result.Timeouts.StallSeconds, TimeoutSamples = result.Timeouts.Samples, TimeoutReason = result.Timeouts.Reason,
                ConfiguredContextTokens = context?.ConfiguredTokens, ReportedContextTokens = context?.ReportedTokens, ContextSource = context?.ReportedSource, ContextComparison = context == null ? null : ServerJson.EnumText(context.Comparison), ContextReason = context?.Reason,
                CacheColdMedianMs = Finite(result.Cache?.ColdMedianMs), CacheWarmMedianMs = Finite(result.Cache?.WarmMedianMs), ContentWithheld = !content && (result.Samples.Any(s => s.Error != null) || (result.Messages ?? new List<ReportMessage>()).Any(m => m.Code == ReportMessageCodes.ContextNotReached)),
                Workloads = result.Workloads.Take(1000).Select(w => new RunPerformanceWorkload
                {
                    Probe = Probe(w.Probe), Name = Cut(w.Name, 256), Concurrency = w.Concurrency, TargetInputTokens = w.TargetInputTokens, Requests = w.Requests, Succeeded = w.Succeeded, Failed = w.Failed, Retries = w.Retries, Failures = w.Failures.Where(f => f.Key.Length > 0).GroupBy(f => Char.ToLowerInvariant(f.Key[0]) + f.Key.Substring(1)).ToDictionary(g => g.Key, g => g.Sum(f => f.Value)),
                    Complete = w.Complete, SkipReason = w.SkipReason, IncompleteReason = w.IncompleteReason, RequestsPerSecond = Finite(w.RequestsPerSecond), OutputTokensPerSecond = Finite(w.TotalOutputTokensPerSecond), TokensEstimated = w.TokensEstimated
                }).ToList()
            };
        }

        /// <summary>
        /// Ids of the runs that a result says it waited for.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <returns>Ids, at most 10.</returns>
        /// <exception cref="ArgumentNullException">result is null.</exception>
        public static List<string> SharedRuns(PerformanceResult result)
        {
            Require.NotNull(result, nameof(result));
            string? named = result.Messages?.Where(m => m.Code == ReportMessageCodes.MeasurementShared).Select(m => m.Parameters.GetValueOrDefault("runs")).FirstOrDefault(r => r != null);
            return named == null ? new List<string>() : named.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(id => id.Length <= 64).Distinct(StringComparer.Ordinal).Take(10).ToList();
        }

        private static IEnumerable<string?> Sentences(PerformanceResult result)
        {
            return result.IncompleteReasons.Take(100).Concat(result.Warnings.Take(100)).Append(result.Timeouts.Reason).Append(result.ContextWindow?.Reason).Concat(result.Workloads.Take(1000).SelectMany(w => new string?[] { w.SkipReason, w.IncompleteReason }));
        }

        // The report explains missing values in sentences, the server in codes.
        private static Dictionary<string, string> Missing(StepSample s)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            string output = !s.Succeeded ? _NoResponse : s.Exchange == null ? _NotMeasured : s.Exchange.Streamed ? "notInResponse" : "endpointDidNotStream";
            string transport = !s.Succeeded ? _NoResponse : s.Exchange == null ? _NotMeasured : "notReportedByTransport";
            string rate = !s.Succeeded ? _NoResponse : "notApplicable";
            Add(ret, "headersMs", s.HeadersMs, transport);
            Add(ret, "firstByteMs", s.FirstByteMs, transport);
            Add(ret, "firstOutputMs", s.FirstOutputMs, output);
            Add(ret, "lastOutputMs", s.LastOutputMs, output);
            Add(ret, "totalMs", s.TotalMs, rate);
            Add(ret, "inputTokens", s.InputTokens, rate);
            Add(ret, "outputTokens", s.OutputTokens, rate);
            Add(ret, "outputTokensPerSecond", s.OutputTokensPerSecond, s.FirstOutputMs == null ? output : rate);
            Add(ret, "endToEndTokensPerSecond", s.EndToEndTokensPerSecond, rate);
            return ret;
        }

        private static void Add(Dictionary<string, string> missing, string name, double? value, string reason)
        {
            if (value == null) missing[name] = reason;
        }

        private static string? Name(string text)
        {
            return String.IsNullOrWhiteSpace(text) ? null : Cut(text, 256);
        }

        private static double? Finite(double? value)
        {
            return value == null || !Double.IsFinite(value.Value) ? null : Math.Max(0, value.Value);
        }

        private static string Cut(string text, int max)
        {
            return text.Length > max ? text.Substring(0, max) : text;
        }
    }
}

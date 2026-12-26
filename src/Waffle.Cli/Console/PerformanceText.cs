namespace Waffle.Cli.Console
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Performance;
    using Waffle.Reporting;

    /// <summary>
    /// Performance plans and results as plain text. Thread safe (stateless).
    /// </summary>
    public static class PerformanceText
    {
        /// <summary>
        /// A plan: its workloads and the estimate.
        /// </summary>
        /// <param name="plan">Plan. Not null.</param>
        /// <returns>Text.</returns>
        public static string Plan(PerformancePlan plan)
        {
            ArgumentNullException.ThrowIfNull(plan);
            StringBuilder sb = new StringBuilder("Dry run (no requests sent)\n\n");
            if (plan.Workloads.Count > 0)
            {
                List<string[]> rows = new List<string[]> { new string[] { "Workload", "Input", "Output", "Clients", "Warm-up", "Repetitions", "Requests" } };
                foreach (PlannedWorkload w in plan.Workloads)
                    rows.Add(new string[] { w.Name, Whole(w.InputTokens), Whole(w.OutputTokens), Whole(w.Concurrency), Whole(w.WarmupIterations), Whole(w.Repetitions), w.SkipReason != null ? "skipped" : Whole(w.Requests) });
                Table(sb, rows);
                foreach (ReportMessage w in plan.Warnings) sb.Append("Warning: ").Append(w.Text).Append(".\n");
                foreach (PlannedWorkload w in plan.Workloads.Where(w => w.SkipReason != null)) sb.Append(w.Name).Append(" is skipped: it ").Append(w.SkipReason).Append(".\n");
                sb.Append('\n');
            }
            sb.Append("Requests:       ").Append(Whole(plan.Requests)).Append(", before retries\n");
            sb.Append("Input tokens:   about ").Append(Whole(plan.EstimatedInputTokens)).Append('\n');
            sb.Append("Output tokens:  up to ").Append(Whole(plan.EstimatedOutputTokens)).Append('\n');
            if (plan.EstimatedCostUsd != null) sb.Append("Cost:           up to $").Append(plan.EstimatedCostUsd.Value.ToString("0.00##", CultureInfo.InvariantCulture)).Append('\n');
            if (plan.Probes.ContainsKey(PerformanceProbes.ContextWindow)) sb.Append("The context-window probe asks the endpoint for its limit and uses no tokens.\n");
            return sb.ToString();
        }

        /// <summary>
        /// A result: latency and rate tables, context window, cache, timeout suggestions, usage and warnings.
        /// </summary>
        /// <param name="r">Result. Not null.</param>
        /// <returns>Text.</returns>
        public static string Result(PerformanceResult r)
        {
            ArgumentNullException.ThrowIfNull(r);
            StringBuilder sb = new StringBuilder();
            sb.Append("Performance of ").Append(r.Model);
            if (!String.IsNullOrEmpty(r.ServedModel) && r.ServedModel != r.Model) sb.Append(" (served ").Append(r.ServedModel).Append(')');
            if (!String.IsNullOrEmpty(r.Endpoint)) sb.Append(" at ").Append(r.Endpoint);
            sb.Append('\n');
            if (!r.Complete) sb.Append("INCOMPLETE: ").Append(String.Join("; ", r.IncompleteReasons)).Append('\n');
            sb.Append('\n');

            List<PerformanceWorkload> ran = r.Workloads.Where(w => w.SkipReason == null).ToList();
            if (ran.Count > 0)
            {
                sb.Append("Latency in ms\n");
                List<string[]> rows = new List<string[]> { new string[] { "Workload", "OK", "Failed", "Headers", "First byte", "First output", "Last output", "Total", "Std dev", "Max", "p95", "p99" } };
                foreach (PerformanceWorkload w in ran)
                {
                    // The spread columns describe the first output, or the total time when nothing was streamed.
                    MetricStatistics spread = w.FirstOutput.Count > 0 ? w.FirstOutput : w.Total;
                    rows.Add(new string[]
                    {
                        w.Name, Whole(w.Succeeded), Whole(w.Failed), Ms(w.Headers.Median), Ms(w.FirstByte.Median), Ms(w.FirstOutput.Median), Ms(w.LastOutput.Median), Ms(w.Total.Median),
                        Ms(spread.StandardDeviation), Ms(spread.Maximum), Ms(spread.P95), Ms(spread.P99)
                    });
                }
                Table(sb, rows);
                sb.Append("Times are medians. Std dev, max, p95 and p99 describe the first output, or the total time without streaming.\n");
                sb.Append("p95 needs ").Append(PerformanceMath.MinimumP95Samples).Append(" samples and p99 needs ").Append(PerformanceMath.MinimumP99Samples).Append(".\n\n");

                sb.Append("Output tokens per second\n");
                rows = new List<string[]> { new string[] { "Workload", "Input", "Output", "After first", "Lowest", "End to end", "All clients", "Requests/s" } };
                foreach (PerformanceWorkload w in ran)
                {
                    rows.Add(new string[]
                    {
                        w.Name, Marked(Tokens(w.InputTokens.Median), w.InputTokens.Estimated), Marked(Tokens(w.OutputTokens.Median), w.OutputTokens.Estimated),
                        Marked(Rate(w.OutputRate.Median), w.OutputRate.Estimated), Marked(Rate(w.OutputRate.Minimum), w.OutputRate.Estimated),
                        Marked(Rate(w.EndToEndRate.Median), w.EndToEndRate.Estimated), Marked(Rate(w.TotalOutputTokensPerSecond), w.TokensEstimated), Rate(w.RequestsPerSecond)
                    });
                }
                Table(sb, rows);
                if (ran.Any(w => w.InputTokens.Estimated || w.OutputTokens.Estimated)) sb.Append("~ rests on an estimated token count.\n");
                sb.Append('\n');
            }

            if (r.ContextWindow != null) sb.Append(Context(r.ContextWindow));
            if (r.Cache != null) sb.Append(Cache(r.Cache));
            sb.Append(Timeouts(r.Timeouts));
            sb.Append("Usage:           ").Append(Whole(r.Usage.Requests)).Append(" requests, ").Append(Whole(r.Usage.InputTokens)).Append(" input and ").Append(Whole(r.Usage.OutputTokens)).Append(" output tokens")
                .Append(r.Usage.Estimated ? " (partly estimated)" : "").Append(r.Usage.CostUsd != null ? ", $" + r.Usage.CostUsd.Value.ToString("0.00##", CultureInfo.InvariantCulture) : "").Append('\n');
            sb.Append("Seed:            ").Append(r.Seed.ToString(CultureInfo.InvariantCulture)).Append('\n');
            foreach (string w in r.Warnings) sb.Append("Warning: ").Append(w).Append('\n');
            return sb.ToString();
        }

        private static string Context(ContextWindowResult c)
        {
            string configured = Whole(c.ConfiguredTokens) + " configured (" + c.ConfiguredOrigin + ")";
            if (c.ReportedTokens == null) return "Context window:  " + configured + "; not reported: " + c.Reason + "\n";
            string kind = c.ReportedKind == ContextWindowKindEnum.Served ? "served" : c.ReportedKind == ContextWindowKindEnum.Setting ? "set for the model" : "supported by the model";
            return "Context window:  " + configured + "; " + Whole(c.ReportedTokens.Value) + " " + kind + " (" + c.ReportedSource + ")\n";
        }

        private static string Cache(CacheBenefit c)
        {
            if (c.SavedMs == null) return "Prompt cache:    not measured\n";
            string cached = c.MedianCachedInputTokens == null ? "cached tokens not reported" : Tokens(c.MedianCachedInputTokens) + " cached tokens reported";
            return "Prompt cache:    " + c.Basis + " " + Ms(c.ColdMedianMs) + " ms without, " + Ms(c.WarmMedianMs) + " ms with a repeated prompt; " + cached + "\n";
        }

        private static string Timeouts(TimeoutSuggestion t)
        {
            if (t.RequestSeconds == null) return "Timeouts:        no suggestion: " + t.Reason + "\n";
            string rate = t.LowestOutputTokensPerSecond == null ? "an unknown output rate" : "a lowest rate of " + (t.RateEstimated ? "~" : "") + Rate(t.LowestOutputTokensPerSecond) + " tokens/s";
            return "Timeouts:        suggested: request " + Whole(t.RequestSeconds.Value) + " s, inactivity " + Whole(t.InactivitySeconds ?? 0) + " s, stall " + Whole(t.StallSeconds ?? 0) + " s\n"
                + "                 from a slowest first output of " + Ms(t.SlowestFirstOutputMs) + " ms" + (t.FirstOutputFromTotal ? " (total time where nothing was streamed)" : "") + " and " + rate + "\n";
        }

        private static void Table(StringBuilder sb, List<string[]> rows)
        {
            int[] widths = new int[rows[0].Length];
            foreach (string[] row in rows)
                for (int i = 0; i < widths.Length; i++) widths[i] = Math.Max(widths[i], row[i].Length);
            foreach (string[] row in rows)
            {
                StringBuilder line = new StringBuilder();
                for (int i = 0; i < widths.Length; i++) line.Append(i == 0 ? row[i].PadRight(widths[i]) : "  " + row[i].PadLeft(widths[i]));
                sb.Append(line.ToString().TrimEnd()).Append('\n');
            }
        }

        private static string Marked(string text, bool estimated)
        {
            return estimated && text != "-" ? "~" + text : text;
        }

        private static string Whole(long value)
        {
            return value.ToString("#,0", CultureInfo.InvariantCulture);
        }

        private static string Tokens(double? value)
        {
            return value == null ? "-" : value.Value.ToString("#,0", CultureInfo.InvariantCulture);
        }

        private static string Ms(double? value)
        {
            return value == null ? "-" : value.Value.ToString(value.Value < 10 ? "0.0" : "#,0", CultureInfo.InvariantCulture);
        }

        private static string Rate(double? value)
        {
            return value == null ? "-" : value.Value.ToString("#,0.0", CultureInfo.InvariantCulture);
        }
    }
}

namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Packs;
    using Waffle.Performance;

    /// <summary>
    /// The performance and task pack sections of a Markdown report. Thread safe (stateless).
    /// </summary>
    internal static class StepSections
    {
        internal const string Note = "This step never enters a score.\n\n";
        private const int _MaxReasons = 3;

        internal static void Performance(StringBuilder sb, PerformanceResult result)
        {
            ArgumentNullException.ThrowIfNull(sb);
            ArgumentNullException.ThrowIfNull(result);
            sb.Append("## Performance\n\n").Append(Note);
            if (!result.Complete) sb.Append("**Incomplete: ").Append(MarkdownReportWriter.Text(String.Join("; ", result.IncompleteReasons))).Append("**\n\n");
            if (result.Workloads.Count > 0)
            {
                sb.Append("| Workload | OK | Failed | First output ms | Total ms | Output tokens/s | Requests/s |\n|---|---|---|---|---|---|---|\n");
                foreach (PerformanceWorkload w in result.Workloads)
                {
                    sb.Append("| ").Append(MarkdownReportWriter.Cell(w.Name)).Append(" | ");
                    if (w.SkipReason != null)
                    {
                        sb.Append("skipped: ").Append(MarkdownReportWriter.Cell(w.SkipReason)).Append(" | | | | | |\n");
                        continue;
                    }
                    sb.Append(w.Succeeded).Append(" | ").Append(w.Failed).Append(" | ").Append(Number(w.FirstOutput.Median, "0.#")).Append(" | ").Append(Number(w.Total.Median, "0.#")).Append(" | ")
                        .Append(w.OutputRate.Estimated && w.OutputRate.Median != null ? "~" : "").Append(Number(w.OutputRate.Median, "0.0")).Append(" | ").Append(Number(w.RequestsPerSecond, "0.00")).Append(" |\n");
                }
                sb.Append("\nTimes and rates are medians. ~ rests on an estimated token count.\n\n");
            }
            if (result.ContextWindow != null)
                sb.Append("- Context window: ").Append(Whole(result.ContextWindow.ConfiguredTokens)).Append(" tokens configured, ")
                    .Append(result.ContextWindow.ReportedTokens == null ? "none reported" : Whole(result.ContextWindow.ReportedTokens.Value) + " reported").Append('\n');
            TimeoutSuggestion t = result.Timeouts;
            if (t.RequestSeconds != null)
                sb.Append("- Suggested timeouts: request ").Append(t.RequestSeconds.Value).Append(" s, inactivity ").Append(t.InactivitySeconds ?? 0).Append(" s, stall ").Append(t.StallSeconds ?? 0).Append(" s\n");
            sb.Append("- Usage: ").Append(Whole(result.Usage.Requests)).Append(" requests, ").Append(Whole(result.Usage.InputTokens)).Append(" input and ").Append(Whole(result.Usage.OutputTokens)).Append(" output tokens")
                .Append(Cost(result.Usage.CostUsd)).Append('\n');
            foreach (string w in result.Warnings) sb.Append("- Warning: ").Append(MarkdownReportWriter.Text(w)).Append('\n');
            sb.Append('\n');
        }

        internal static void Packs(StringBuilder sb, PackEvaluation result)
        {
            ArgumentNullException.ThrowIfNull(sb);
            ArgumentNullException.ThrowIfNull(result);
            sb.Append("## Task packs\n\n").Append(Note);
            if (!result.Complete) sb.Append("**Incomplete: ").Append(MarkdownReportWriter.Text(result.StopReason ?? "some trials did not run")).Append("**\n\n");
            foreach (PackResult p in result.Packs)
            {
                sb.Append("### ").Append(MarkdownReportWriter.Text(p.Id)).Append(" v").Append(p.Version).Append("\n\n");
                sb.Append("Pass rate ").Append(Percent(p.PassRate));
                if (p.PassRate != null) sb.Append(", 95% interval ").Append(Percent(p.IntervalLow)).Append(" to ").Append(Percent(p.IntervalHigh)).Append(", ").Append(p.GradedTasks).Append(" graded tasks");
                sb.Append(". Content hash ").Append(MarkdownReportWriter.Text(p.ContentHash)).Append(".\n\n");
                sb.Append("| Task | Pass rate | Passed | Failed | Could not run | Not graded |\n|---|---|---|---|---|---|\n");
                foreach (PackTaskSummary t in p.Tasks)
                {
                    sb.Append("| ").Append(MarkdownReportWriter.Cell(t.Task)).Append(" | ").Append(Percent(t.PassRate));
                    foreach (TaskOutcomeEnum outcome in new TaskOutcomeEnum[] { TaskOutcomeEnum.Passed, TaskOutcomeEnum.Failed, TaskOutcomeEnum.CouldNotRun, TaskOutcomeEnum.NotGraded })
                        sb.Append(" | ").Append(t.Trials.Count(r => r.Outcome == outcome));
                    sb.Append(" |\n");
                }
                sb.Append('\n');
                List<string> reasons = p.Tasks.SelectMany(t => t.Trials.Where(r => r.Outcome != TaskOutcomeEnum.Passed && r.Reason.Length > 0).Select(r => t.Task + ": " + r.Reason).Distinct(StringComparer.Ordinal).Take(_MaxReasons)).ToList();
                foreach (string reason in reasons) sb.Append("- ").Append(MarkdownReportWriter.Text(reason)).Append('\n');
                if (reasons.Count > 0) sb.Append('\n');
            }
            sb.Append("- Usage: ").Append(Whole(result.Requests)).Append(" requests, ").Append(Whole(result.InputTokens)).Append(" input and ").Append(Whole(result.OutputTokens)).Append(" output tokens")
                .Append(Cost(result.CostUsd)).Append('\n');
            if (result.JudgeRequests > 0)
                sb.Append("- Usage with the judge: ").Append(Whole(result.RequestsWithJudge)).Append(" requests, ").Append(Whole(result.TokensWithJudge)).Append(" tokens")
                    .Append(result.CostUsdWithJudge == null ? ", cost not known" : Cost(result.CostUsdWithJudge)).Append('\n');
            foreach (string w in result.Warnings) sb.Append("- Warning: ").Append(MarkdownReportWriter.Text(w)).Append('\n');
            sb.Append('\n');
        }

        private static string Cost(decimal? usd)
        {
            return usd == null ? "" : ", " + UsdText.Fixed(usd.Value);
        }

        private static string Number(double? value, string format)
        {
            return value == null ? "n/a" : value.Value.ToString(format, CultureInfo.InvariantCulture);
        }

        private static string Percent(double? value)
        {
            return value == null ? "n/a" : (value.Value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        private static string Whole(long value)
        {
            return value.ToString("#,0", CultureInfo.InvariantCulture);
        }
    }
}

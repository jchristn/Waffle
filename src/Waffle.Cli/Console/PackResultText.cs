namespace Waffle.Cli.Console
{
    using System;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cli.Commands;
    using Waffle.Packs;

    /// <summary>
    /// Task pack results as plain text. Thread safe (stateless).
    /// </summary>
    public static class PackResultText
    {
        /// <summary>
        /// Outcomes per task with the reasons for those that did not pass, a line per pack, and warnings.
        /// </summary>
        /// <param name="result">Result. Not null.</param>
        /// <returns>Text ending with a newline, or empty.</returns>
        /// <exception cref="ArgumentNullException">result is null.</exception>
        public static string Result(PackEvaluation result)
        {
            ArgumentNullException.ThrowIfNull(result);
            StringBuilder sb = new StringBuilder();
            foreach (PackResult p in result.Packs)
            {
                foreach (PackTaskSummary t in p.Tasks)
                {
                    sb.AppendLine("  " + CliText.Printable(t.Task).PadRight(20) + String.Join(", ", t.Trials.GroupBy(r => r.Outcome).OrderBy(g => g.Key).Select(g => g.Count() + " " + Outcome(g.Key))));
                    foreach (string reason in t.Trials.Where(r => r.Reason.Length > 0 && r.Outcome != TaskOutcomeEnum.Passed).Select(r => r.Reason).Distinct(StringComparer.Ordinal).Take(3))
                        sb.AppendLine("    " + CliText.Printable(reason));
                }
                sb.AppendLine(CliText.Printable(p.Id) + " v" + p.Version + ": pass rate " + Percent(p.PassRate) + (p.PassRate == null ? "" : " (95% interval " + Percent(p.IntervalLow) + " to " + Percent(p.IntervalHigh) + ", " + p.GradedTasks + " tasks)")
                    + ", " + p.Passed + " passed, " + p.Failed + " failed, " + p.CouldNotRun + " could not run, " + p.NotGraded + " not graded");
            }
            if (result.JudgeRequests > 0)
            {
                CultureInfo c = CultureInfo.InvariantCulture;
                sb.AppendLine("Usage with the judge: " + result.RequestsWithJudge.ToString(c) + " requests, " + result.TokensWithJudge.ToString(c) + " tokens, " + (result.CostUsdWithJudge == null ? "cost not known" : CliText.Usd(result.CostUsdWithJudge.Value)));
                sb.AppendLine("Without the judge: " + result.Requests.ToString(c) + " requests, " + result.TokensWithoutJudge.ToString(c) + " tokens, " + (result.CostUsd == null ? "cost not known" : CliText.Usd(result.CostUsd.Value)));
            }
            foreach (string warning in result.Warnings) sb.AppendLine("warning: " + CliText.Printable(warning));
            if (!result.Complete) sb.AppendLine("Incomplete: " + CliText.Printable(result.StopReason ?? "some trials did not run") + ".");
            return sb.ToString();
        }

        /// <summary>
        /// An outcome as in the JSON results, for example couldNotRun.
        /// </summary>
        /// <param name="outcome">Outcome.</param>
        /// <returns>Text.</returns>
        public static string Outcome(TaskOutcomeEnum outcome)
        {
            CliGuard.Defined(outcome, nameof(outcome));
            string name = outcome.ToString();
            return Char.ToLowerInvariant(name[0]) + name.Substring(1);
        }

        private static string Percent(double? value)
        {
            return value == null ? "none" : (value.Value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }
    }
}

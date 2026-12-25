namespace Waffle.Cli.Console
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Reporting;

    /// <summary>
    /// Renders the end-of-run summary for stderr. Thread safe (stateless).
    /// </summary>
    public static class SummaryTable
    {
        /// <summary>
        /// Render the summary: incomplete banner, dimension table, overall, strengths and weaknesses, and the results
        /// of the performance and packs steps when they ran.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <param name="style">Styles. Not null.</param>
        /// <returns>Text.</returns>
        public static string Render(EvaluationReport report, ConsoleStyle style)
        {
            return Render(report, style, new TableRenderOptions { Color = style != null && style.Enabled });
        }

        /// <summary>
        /// Render the summary with explicit table options.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <param name="style">Styles. Not null.</param>
        /// <param name="table">Table options. Not null.</param>
        /// <returns>Text.</returns>
        public static string Render(EvaluationReport report, ConsoleStyle style, TableRenderOptions table)
        {
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(style);
            ArgumentNullException.ThrowIfNull(table);
            StringBuilder sb = new StringBuilder();
            if (!report.Complete)
                sb.AppendLine(style.Red(style.Bold("INCOMPLETE RUN: " + (report.IncompleteReason ?? "unknown reason"))));
            List<IGrouping<string, TrialResult>> errors = report.Cases.SelectMany(c => c.Trials)
                .Where(t => t.Status == TrialStatusEnum.Error && !String.IsNullOrEmpty(t.Error))
                .GroupBy(t => t.Error!, StringComparer.Ordinal)
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).ToList();
            if (errors.Count > 0)
            {
                sb.AppendLine(errors.Count == 1 ? "Error from the model or subject:" : "Most common errors from the model or subject:");
                foreach (IGrouping<string, TrialResult> g in errors.Take(3))
                    sb.AppendLine("  " + style.Red(g.Count().ToString(CultureInfo.InvariantCulture) + (g.Count() == 1 ? " trial: " : " trials: ")) + Shorten(g.Key, 200));
            }
            sb.AppendLine();
            sb.Append(ResultTables.Dimensions(report, table));
            if (report.Strengths.Count > 0)
            {
                sb.AppendLine();
                foreach (string s in report.Strengths) sb.AppendLine(Labeled(s, "Strong: ", style.Green));
            }
            if (report.Weaknesses.Count > 0)
            {
                if (report.Strengths.Count < 1) sb.AppendLine();
                foreach (string s in report.Weaknesses) sb.AppendLine(Labeled(s, "Weak: ", style.Red));
            }
            if (report.Performance != null) sb.AppendLine().Append(style.Bold("Performance step")).AppendLine(" (never enters a score)").Append(PerformanceText.Result(report.Performance));
            if (report.Packs != null) sb.AppendLine().Append(style.Bold("Packs step")).AppendLine(" (never enters a score)").Append(PackResultText.Result(report.Packs));
            if ((report.Performance != null || report.Packs != null) && report.Warnings.Count > 0) sb.AppendLine();
            foreach (string w in report.Warnings) sb.AppendLine(style.Yellow("Warning: ") + w);
            sb.AppendLine();
            return sb.ToString();
        }

        /// <summary>
        /// Color the label at the start of a strength or weakness. The library writes the label into the text
        /// ("Strong: output. ..."); a text without it gets one.
        /// </summary>
        /// <param name="text">Strength or weakness text.</param>
        /// <param name="label">Label, for example "Strong: ".</param>
        /// <param name="color">Color for the label.</param>
        /// <returns>Text with a colored label.</returns>
        public static string Labeled(string text, string label, Func<string, string> color)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(label);
            ArgumentNullException.ThrowIfNull(color);
            string rest = text.StartsWith(label, StringComparison.Ordinal) ? text.Substring(label.Length) : text;
            return color(label) + rest;
        }

        /// <summary>
        /// Format a score.
        /// </summary>
        /// <param name="v">Score or null.</param>
        /// <returns>Text.</returns>
        public static string Score(double? v)
        {
            return v == null ? "-" : v.Value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Format an interval.
        /// </summary>
        /// <param name="low">Low.</param>
        /// <param name="high">High.</param>
        /// <returns>Text.</returns>
        public static string Interval(double? low, double? high)
        {
            if (low == null || high == null) return "-";
            return low.Value.ToString("0.00", CultureInfo.InvariantCulture) + " to " + high.Value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private static string Shorten(string text, int max)
        {
            string one = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return one.Length > max ? one.Substring(0, max) + "..." : one;
        }
    }
}

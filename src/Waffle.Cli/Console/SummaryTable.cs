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
        /// Render the summary: incomplete banner, dimension table, overall, strengths and weaknesses.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <param name="style">Styles. Not null.</param>
        /// <returns>Text.</returns>
        public static string Render(EvaluationReport report, ConsoleStyle style)
        {
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(style);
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
            sb.AppendLine(Row("Dimension", "Score", "95% interval", "Cases", "Confidence"));
            sb.AppendLine(Row(new string('-', 16), new string('-', 6), new string('-', 13), new string('-', 6), new string('-', 12)));
            foreach (DimensionResult d in report.Dimensions)
            {
                string conf = d.Confidence.Label.ToString();
                bool graded = report.Cases.Any(c => c.Dimension == d.Id && c.Trials.Any(t => t.Status == TrialStatusEnum.Graded));
                if (graded) sb.AppendLine(Row(d.Id, Score(d.Score), Interval(d.Low, d.High), d.Cases.ToString(CultureInfo.InvariantCulture), conf));
                else sb.AppendLine(Row(d.Id, "-", "not graded", d.Cases.ToString(CultureInfo.InvariantCulture), conf));
            }
            sb.AppendLine(Row(new string('-', 16), new string('-', 6), new string('-', 13), new string('-', 6), new string('-', 12)));
            bool anyGraded = report.Cases.Any(c => c.Trials.Any(t => t.Status == TrialStatusEnum.Graded));
            if (anyGraded) sb.AppendLine(Row("overall", Score(report.Overall.Score), Interval(report.Overall.Low, report.Overall.High), "", ""));
            else sb.AppendLine(Row("overall", "-", "not graded", "", ""));
            if (report.Strengths.Count > 0)
            {
                sb.AppendLine();
                foreach (string s in report.Strengths) sb.AppendLine(style.Green("Strong: ") + s);
            }
            if (report.Weaknesses.Count > 0)
            {
                if (report.Strengths.Count < 1) sb.AppendLine();
                foreach (string s in report.Weaknesses) sb.AppendLine(style.Red("Weak: ") + s);
            }
            foreach (string w in report.Warnings) sb.AppendLine(style.Yellow("Warning: ") + w);
            return sb.ToString();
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

        private static string Row(string a, string b, string c, string d, string e)
        {
            List<string> cells = new List<string> { a.PadRight(16), b.PadLeft(6), c.PadLeft(13), d.PadLeft(6), e };
            return String.Join("  ", cells).TrimEnd();
        }

        private static string Shorten(string text, int max)
        {
            string one = text.Replace("\r", " ").Replace("\n", " ").Trim();
            return one.Length > max ? one.Substring(0, max) + "..." : one;
        }
    }
}

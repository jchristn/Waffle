namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Comparison;
    using Waffle.Reporting;

    /// <summary>
    /// The "table" output format of report and compare: a TUIKit table for reading in a terminal.
    /// </summary>
    public static class TerminalTables
    {
        /// <summary>
        /// The format to print: --format when given, otherwise "table" when the text goes to an interactive stdout
        /// and "md" when it goes to a file or a pipe.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Arguments. Not null.</param>
        /// <param name="output">Output file, or null for stdout.</param>
        /// <returns>table, md or json.</returns>
        public static string Format(CliEnvironment env, ParsedArguments a, string? output)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            string? format = a.GetString("--format");
            if (!String.IsNullOrEmpty(format)) return format;
            return String.IsNullOrEmpty(output) && !env.StdoutRedirected ? "table" : "md";
        }

        /// <summary>
        /// A report as a table: a header line, the dimension table, strengths, weaknesses and warnings.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Arguments (reads --no-color). Not null.</param>
        /// <param name="output">Output file, or null for stdout (colors only on stdout).</param>
        /// <param name="report">Report. Not null.</param>
        /// <returns>Text.</returns>
        public static string Report(CliEnvironment env, ParsedArguments a, string? output, EvaluationReport report)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            ArgumentNullException.ThrowIfNull(report);
            ConsoleStyle style = Style(env, a, output);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(style.Bold(report.Subject.Model) + Describe(report));
            sb.Append(SummaryTable.Render(report, style, Options(env, style, output)));
            return sb.ToString();
        }

        /// <summary>
        /// A comparison as a table: the two models, the dimension table with significant sub-dimensions, warnings,
        /// unmatched cases and a final RESULT line, as in the Markdown output.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Arguments (reads --no-color). Not null.</param>
        /// <param name="comparison">Comparison. Not null.</param>
        /// <returns>Text.</returns>
        public static string Comparison(CliEnvironment env, ParsedArguments a, ComparisonReport comparison)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            ArgumentNullException.ThrowIfNull(comparison);
            ConsoleStyle style = Style(env, a, null);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Baseline  " + style.Bold(comparison.BaselineModel) + style.Dim("  " + comparison.BaselineRunId));
            sb.AppendLine("Candidate " + style.Bold(comparison.CandidateModel) + style.Dim("  " + comparison.CandidateRunId));
            sb.AppendLine(style.Dim("Significant: sign test p < " + comparison.Options.Alpha.ToString("0.##", CultureInfo.InvariantCulture)
                + ", interval excludes 0, " + comparison.Options.MinMatchedCases.ToString(CultureInfo.InvariantCulture)
                + "+ matched cases. Drops under " + comparison.Options.Tolerance.ToString("0.##", CultureInfo.InvariantCulture) + " never fail."));
            sb.AppendLine();
            sb.Append(ResultTables.Comparison(comparison, Options(env, style, null)));
            int hidden = comparison.SubDimensions.Count(s => !s.Significant);
            if (hidden > 0)
                sb.AppendLine(style.Dim(hidden.ToString(CultureInfo.InvariantCulture) + " sub-dimensions without a significant change are not shown (see --format md)."));
            foreach (string w in comparison.Warnings) sb.AppendLine(style.Yellow("Warning: ") + w);
            if (comparison.UnmatchedCases.Count > 0)
                sb.AppendLine(style.Yellow("Unmatched cases: ") + comparison.UnmatchedCases.Count.ToString(CultureInfo.InvariantCulture));
            string verdict = "RESULT: " + comparison.Result;
            sb.AppendLine(comparison.Regression ? style.Red(style.Bold(verdict)) : style.Green(style.Bold(verdict)));
            return sb.ToString();
        }

        private static string Describe(EvaluationReport report)
        {
            List<string> parts = new List<string>();
            if (!String.IsNullOrEmpty(report.Subject.ServedModel) && !String.Equals(report.Subject.ServedModel, report.Subject.Model, StringComparison.Ordinal))
                parts.Add("served " + report.Subject.ServedModel);
            parts.Add(report.Subject.Access);
            if (!String.IsNullOrEmpty(report.Settings.Label)) parts.Add("label " + report.Settings.Label);
            parts.Add(report.StartedUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC");
            parts.Add("seed " + report.Settings.Seed.ToString(CultureInfo.InvariantCulture));
            parts.Add(report.RunId);
            return "  " + String.Join(", ", parts);
        }

        private static ConsoleStyle Style(CliEnvironment env, ParsedArguments a, string? output)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            bool color = String.IsNullOrEmpty(output) && !env.StdoutRedirected && !env.NoColor && !a.GetFlag("--no-color");
            return new ConsoleStyle(color);
        }

        private static TableRenderOptions Options(CliEnvironment env, ConsoleStyle style, string? output)
        {
            if (!String.IsNullOrEmpty(output)) return new TableRenderOptions { Color = false, Unicode = true, Width = 160 };
            return TableRenderOptions.For(env, env.Stdout, style);
        }
    }
}

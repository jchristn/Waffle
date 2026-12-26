namespace Waffle.Cli.Console
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using TUIKit;
    using TUIKit.Terminal;
    using TUIKit.Widgets;
    using Waffle.Comparison;
    using Waffle.Reporting;

    /// <summary>
    /// Renders result tables for the terminal with TUIKit: rounded borders, score bars and colored confidence labels.
    /// Falls back to plain ASCII when the output cannot show box drawing characters. Thread safe (stateless).
    /// </summary>
    public static class ResultTables
    {
        /// <summary>
        /// Score at or above which a bar is green, as in the TUI.
        /// </summary>
        public const double StrongThreshold = 0.9;

        /// <summary>
        /// Score at or below which a bar is red, as in the TUI.
        /// </summary>
        public const double WeakThreshold = 0.6;

        /// <summary>
        /// Width of a score bar in cells.
        /// </summary>
        public const int BarWidth = 12;

        /// <summary>
        /// Render the dimension table of a report: one row per dimension and an overall row.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        /// <param name="options">Rendering options. Not null.</param>
        /// <returns>Text ending with a newline.</returns>
        public static string Dimensions(EvaluationReport report, TableRenderOptions options)
        {
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(options);
            Table table = NewTable(options, "Dimension", "Score", "Compliance", "95% interval", "Cases", "Confidence");
            table.SetAlignment(1, CellAlignment.Right);
            table.SetAlignment(3, CellAlignment.Right);
            table.SetAlignment(4, CellAlignment.Right);
            foreach (DimensionResult d in report.Dimensions)
            {
                bool graded = report.Cases.Any(c => c.Dimension == d.Id && c.Trials.Any(t => t.Status == TrialStatusEnum.Graded));
                table.AddRow(
                    Text.From(d.Id),
                    ScoreText(graded ? d.Score : null),
                    BarText(graded ? d.Score : null, options),
                    graded ? Text.From(SummaryTable.Interval(d.Low, d.High)) : Text.From("not graded").Dim(),
                    Text.From(d.Cases.ToString(CultureInfo.InvariantCulture)),
                    ConfidenceText(d.Confidence.Label));
            }
            bool anyGraded = report.Cases.Any(c => c.Trials.Any(t => t.Status == TrialStatusEnum.Graded));
            double? overall = anyGraded ? report.Overall.Score : null;
            int cases = report.Dimensions.Sum(d => d.Cases);
            table.AddRow(
                Text.From("overall").Bold(),
                ScoreText(overall).Bold(),
                BarText(overall, options),
                anyGraded ? Text.From(SummaryTable.Interval(report.Overall.Low, report.Overall.High)).Bold() : Text.From("not graded").Dim(),
                Text.From(cases.ToString(CultureInfo.InvariantCulture)).Bold(),
                Text.Empty);
            return Render(table, options);
        }

        /// <summary>
        /// Render the dimension table of a comparison, with sub-dimensions whose change is significant below it.
        /// </summary>
        /// <param name="comparison">Comparison. Not null.</param>
        /// <param name="options">Rendering options. Not null.</param>
        /// <returns>Text ending with a newline.</returns>
        public static string Comparison(ComparisonReport comparison, TableRenderOptions options)
        {
            ArgumentNullException.ThrowIfNull(comparison);
            ArgumentNullException.ThrowIfNull(options);
            List<DimensionComparison> rows = new List<DimensionComparison>(comparison.Dimensions);
            rows.AddRange(comparison.SubDimensions.Where(s => s.Significant));
            Table table = NewTable(options, "Dimension", "Baseline", "Candidate", "Delta", "95% interval", "Cases", "Change");
            for (int i = 1; i <= 5; i++) table.SetAlignment(i, CellAlignment.Right);
            foreach (DimensionComparison d in rows)
            {
                table.AddRow(
                    Text.From(d.Id),
                    Text.From(SummaryTable.Score(d.Baseline)),
                    Text.From(SummaryTable.Score(d.Candidate)),
                    DeltaText(d),
                    Text.From(d.Low == null || d.High == null ? "n/a" : SignedScore(d.Low) + " to " + SignedScore(d.High)),
                    Text.From(d.MatchedCases.ToString(CultureInfo.InvariantCulture)),
                    ChangeText(d));
            }
            return Render(table, options);
        }

        /// <summary>
        /// A score as text, "-" when null.
        /// </summary>
        /// <param name="score">Score or null.</param>
        /// <returns>Styled text.</returns>
        public static StyledText ScoreText(double? score)
        {
            return score == null ? Text.From("-").Dim() : Text.From(SummaryTable.Score(score));
        }

        /// <summary>
        /// A score bar: green at or above 0.9, red at or below 0.6, yellow between, with a dim track. Eighth blocks give
        /// a finer fill when Unicode is available.
        /// </summary>
        /// <param name="score">Score from 0 to 1, or null for an empty dim track.</param>
        /// <param name="options">Rendering options. Not null.</param>
        /// <returns>Styled text exactly BarWidth cells wide.</returns>
        public static StyledText BarText(double? score, TableRenderOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            char track = options.Unicode ? '░' : '.';
            if (score == null || Double.IsNaN(score.Value)) return Text.From(new string(track, BarWidth)).Dim();
            double v = Math.Max(0, Math.Min(1, score.Value));
            StringBuilder fill = new StringBuilder();
            int used;
            if (options.Unicode)
            {
                int eighths = (int)Math.Round(v * BarWidth * 8, MidpointRounding.AwayFromZero);
                int full = eighths / 8;
                int part = eighths % 8;
                fill.Append('█', full);
                if (part > 0) fill.Append(" ▏▎▍▌▋▊▉"[part]);
                used = full + (part > 0 ? 1 : 0);
            }
            else
            {
                used = (int)Math.Round(v * BarWidth, MidpointRounding.AwayFromZero);
                fill.Append('#', used);
            }
            StyledText bar = Text.From(fill.ToString());
            if (v >= StrongThreshold) bar = bar.Green();
            else if (v <= WeakThreshold) bar = bar.Red();
            else bar = bar.Yellow();
            return bar.Append(Text.From(new string(track, BarWidth - used)).Dim());
        }

        /// <summary>
        /// A confidence label in the TUI badge colors, without brackets.
        /// </summary>
        /// <param name="label">Label.</param>
        /// <returns>Styled text.</returns>
        public static StyledText ConfidenceText(ConfidenceLabelEnum label)
        {
            CliGuard.Defined(label, nameof(label));
            StyledText text = Text.From(label.ToString());
            switch (label)
            {
                case ConfidenceLabelEnum.High: return text.Green();
                case ConfidenceLabelEnum.Medium: return text.Cyan();
                case ConfidenceLabelEnum.Low: return text.Yellow();
                default: return text.Red();
            }
        }

        private static StyledText DeltaText(DimensionComparison d)
        {
            StyledText text = Text.From(d.Delta == null ? "n/a" : SignedScore(d.Delta));
            if (d.Regression) return text.Red().Bold();
            if (d.Improvement) return text.Green().Bold();
            return text;
        }

        private static StyledText ChangeText(DimensionComparison d)
        {
            if (d.Regression) return Text.From("regression").Red().Bold();
            if (d.Improvement) return Text.From("improvement").Green().Bold();
            if (d.Significant) return Text.From("significant").Yellow();
            if (d.Delta == null) return Text.From("not compared").Dim();
            if (d.TooFewCases) return Text.From("too few cases to tell").Yellow();
            if (d.Uncertain) return Text.From("not certain").Yellow();
            return Text.From("not significant").Dim();
        }

        private static string SignedScore(double? v)
        {
            if (v == null) return "n/a";
            double r = Math.Round(v.Value, 2, MidpointRounding.AwayFromZero);
            string s = Math.Abs(r).ToString("0.00", CultureInfo.InvariantCulture);
            return (r < 0 ? "-" : "+") + s;
        }

        internal static Table NewTable(TableRenderOptions options, params string[] headers)
        {
            Table table = new Table(headers, options.Unicode ? TableBorder.Rounded : TableBorder.None);
            table.Sizing = ColumnSizing.FitContent;
            return table;
        }

        internal static string Render(Table table, TableRenderOptions options)
        {
            StringWriter writer = new StringWriter(CultureInfo.InvariantCulture);
            StyledConsole console = new StyledConsole(writer, options.Color ? TerminalColorDepth.Ansi16 : TerminalColorDepth.None);
            console.Hyperlinks = HyperlinkMode.Never;
            console.WriteLine(table, Math.Max(40, options.Width));
            StringBuilder sb = new StringBuilder();
            foreach (string line in writer.ToString().Split('\n'))
            {
                if (line.Length == 0) continue;
                sb.Append(line.TrimEnd()).Append('\n');
            }
            return sb.ToString();
        }
    }
}

namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Text;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Comparison;

    /// <summary>
    /// Two reports side by side: per-dimension and per-sub-dimension baseline, candidate, delta, interval,
    /// significance and regression markers, then warnings and unmatched cases, and the result line.
    /// </summary>
    public class CompareScreen : ITuiScreen
    {
        private readonly ComparisonReport _Comparison;
        private readonly FramedStack _Root;

        /// <inheritdoc />
        public string Title
        {
            get { return "Compare: " + _Comparison.BaselineModel + " vs " + _Comparison.CandidateModel; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="comparison">Comparison. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public CompareScreen(WaffleTuiShell shell, ComparisonReport comparison)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(comparison);
            _Comparison = comparison;

            StyledText result = Text.From("RESULT: " + comparison.Result).Bold();
            result = comparison.Regression ? result.Red() : result.Green();
            LinesView header = new LinesView(new List<StyledText>
            {
                result,
                Text.From("Baseline " + comparison.BaselineModel + " (" + comparison.BaselineRunId + ")   Candidate " + comparison.CandidateModel + " (" + comparison.CandidateRunId + ")"
                    + "   tolerance " + TuiText.Score(comparison.Options.Tolerance))
            });

            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(header), StackSize.Fixed(2), "Result")
                .Add(Pad.Of(Table(comparison.Dimensions)), StackSize.Weighted(2, 4), "Dimensions")
                .Add(Pad.Of(Table(comparison.SubDimensions)), StackSize.Weighted(2, 4), "Sub-dimensions")
                .Add(Pad.Of(new MarkdownView(NotesMarkdown())), StackSize.Weighted(1, 3), "Warnings and unmatched cases");
        }

        /// <summary>
        /// The marker for a row: REGRESSION, improved, or empty.
        /// </summary>
        /// <param name="row">Row.</param>
        /// <returns>Marker text.</returns>
        public static string Marker(DimensionComparison row)
        {
            ArgumentNullException.ThrowIfNull(row);
            if (row.Regression) return "REGRESSION";
            if (row.Improvement) return "improved";
            return "";
        }

        /// <inheritdoc />
        public void OnShown()
        {
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            return false;
        }

        private static DataTable<DimensionComparison> Table(List<DimensionComparison> rows)
        {
            DataTable<DimensionComparison> table = new DataTable<DimensionComparison>()
                .Column(TuiColumns.Of<DimensionComparison>("Id", r => r.Id, true, 3, 12))
                .Column("Baseline", r => TuiText.Score(r.Baseline), true)
                .Column("Candidate", r => TuiText.Score(r.Candidate), true)
                .Column("Delta", r => TuiText.Delta(r.Delta), true)
                .Column(TuiColumns.Fixed<DimensionComparison>("95% interval", r => TuiText.Interval(r.Low, r.High), false, 16))
                .Column("Cases", r => r.MatchedCases.ToString(CultureInfo.InvariantCulture), true)
                .Column("Significant", r => r.Significant ? "yes" : r.TooFewCases ? "too few cases" : r.Uncertain ? "not certain" : "no", true)
                .Column("Marker", r => Marker(r), true);
            table.EmptyText = "Nothing to compare.";
            table.Bind(rows);
            return table;
        }

        private string NotesMarkdown()
        {
            StringBuilder sb = new StringBuilder();
            if (_Comparison.Warnings.Count < 1 && _Comparison.UnmatchedCases.Count < 1) sb.AppendLine("No warnings. Every case matched.");
            foreach (string w in _Comparison.Warnings) sb.AppendLine("- " + TuiText.Plain(w));
            if (_Comparison.UnmatchedCases.Count > 0)
                sb.AppendLine("- " + _Comparison.UnmatchedCases.Count.ToString(CultureInfo.InvariantCulture) + " unmatched case(s): " + TuiText.Truncate(String.Join(", ", _Comparison.UnmatchedCases), 400));
            return sb.ToString();
        }
    }
}

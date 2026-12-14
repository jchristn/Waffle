namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// One dimension: score, interval and confidence with its reasons, the sub-dimension table, the capacity curve
    /// (LineChart) or needle grid (HeatMap) where they apply, and the cases worst first. Enter on a case opens its
    /// detail.
    /// </summary>
    public class DimensionDetailScreen : ITuiScreen
    {
        private readonly WaffleTuiShell _Shell;
        private readonly EvaluationReport _Report;
        private readonly DimensionResult _Dimension;
        private readonly FramedStack _Root;
        private readonly List<CaseResult> _Cases;

        /// <inheritdoc />
        public string Title
        {
            get { return "Dimension: " + _Dimension.Id; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// Cases of the dimension, worst first (graded cases, then not applicable and not run).
        /// </summary>
        public List<CaseResult> Cases
        {
            get { return new List<CaseResult>(_Cases); }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="report">Report. Not null.</param>
        /// <param name="dimension">Dimension. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public DimensionDetailScreen(WaffleTuiShell shell, EvaluationReport report, DimensionResult dimension)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(report);
            ArgumentNullException.ThrowIfNull(dimension);
            _Shell = shell;
            _Report = report;
            _Dimension = dimension;
            _Cases = report.Cases
                .Where(c => String.Equals(c.Dimension, dimension.Id, StringComparison.Ordinal))
                .OrderBy(c => c.Score == null ? 1 : 0)
                .ThenBy(c => c.Score ?? 1.0)
                .ThenBy(c => c.CaseId, StringComparer.Ordinal)
                .ToList();

            _Root = new FramedStack(SplitOrientation.Vertical);
            _Root.Add(Pad.Of(new LinesView(HeaderLines())), StackSize.Fixed(2), TuiText.Plain(dimension.Name.Length > 0 ? dimension.Name : dimension.Id));

            DataTable<SubDimensionResult> subs = new DataTable<SubDimensionResult>()
                .Column(TuiColumns.Of<SubDimensionResult>("Sub-dimension", s => s.Id, true, 3, 16))
                .Column(TuiColumns.Fixed<SubDimensionResult>("Score", s => TuiText.Bar(s.Score, 10) + " " + TuiText.Score(s.Score), true, 16))
                .Column(TuiColumns.Fixed<SubDimensionResult>("95% interval", s => TuiText.Interval(s.Low, s.High), false, 13))
                .Column(TuiColumns.Fixed<SubDimensionResult>("Cases", s => s.Cases.ToString(CultureInfo.InvariantCulture) + (s.Indicative ? " (indicative)" : ""), true, 17))
                .Column(TuiColumns.Fixed<SubDimensionResult>("Confidence", s => "[" + ConfidenceBadge.TextFor(s.Confidence.Label) + "]", true, 14))
                .Column(TuiColumns.Fixed<SubDimensionResult>("Trap / control", s => s.TrapScore == null && s.ControlScore == null ? "" : TuiText.Score(s.TrapScore) + " / " + TuiText.Score(s.ControlScore), false, 15));
            subs.Bind(dimension.SubDimensions);
            _Root.Add(Pad.Of(subs), StackSize.Weighted(1, 4), "Sub-dimensions");

            SubDimensionResult? curveSub = dimension.SubDimensions.FirstOrDefault(s => s.Curve != null && s.Curve.Points.Count > 0);
            if (curveSub != null && curveSub.Curve != null)
                _Root.Add(Pad.Of(new CapacityCurve(curveSub.Curve)), StackSize.Fixed(8), "Capacity curve: " + curveSub.Id);

            SubDimensionResult? gridSub = dimension.SubDimensions.FirstOrDefault(s => s.Grid != null && s.Grid.Cells.Count > 0);
            if (gridSub != null && gridSub.Grid != null)
            {
                HeatMap map = BuildGrid(gridSub.Grid);
                int rows = gridSub.Grid.Cells.Select(c => c.Row).Distinct().Count();
                _Root.Add(Pad.Of(map), StackSize.Fixed(Math.Min(12, rows + 4)), "Grid: " + gridSub.Grid.RowParameter + " by " + gridSub.Grid.ColumnParameter + " (" + gridSub.Id + ")");
            }

            DataTable<CaseResult> cases = new DataTable<CaseResult>()
                .Column(TuiColumns.Of<CaseResult>("Case", c => c.CaseId, true, 3, 16))
                .Column(TuiColumns.Fixed<CaseResult>("Kind", c => c.Kind, true, 10))
                .Column(TuiColumns.Fixed<CaseResult>("Score", c => c.Status == "graded" ? TuiText.Score(c.Score) : c.Status, true, 13))
                .Column(TuiColumns.Fixed<CaseResult>("pass^k / pass@k", c => (c.PassAll ? "yes" : "no") + " / " + (c.PassAny ? "yes" : "no"), false, 16))
                .Column(TuiColumns.Of<CaseResult>("Failing checks", c => FailingChecks(c), false, 3, 16));
            cases.EmptyText = "No cases.";
            cases.Bind(_Cases);
            cases.RowActivated += i =>
            {
                if (i >= 0 && i < _Cases.Count) _Shell.Show(new CaseDetailScreen(_Shell, _Report, _Cases[i]));
            };
            _Root.Add(Pad.Of(cases), StackSize.Weighted(2, 4), "Cases, worst first (Enter opens one)");
        }

        /// <summary>
        /// The two header lines: score with interval and confidence, then counts and the confidence reasons.
        /// </summary>
        /// <returns>Styled lines.</returns>
        public List<StyledText> HeaderLines()
        {
            StyledText line = ComplianceBar.ToStyledText(_Dimension.Score, _Dimension.Low, _Dimension.High, 20, 0.9, 0.6)
                .Append("  ")
                .Append(ConfidenceBadge.ToStyledText(_Dimension.Confidence.Label))
                .Append("  " + _Dimension.Cases.ToString(CultureInfo.InvariantCulture) + " cases, "
                    + _Dimension.Trials.ToString(CultureInfo.InvariantCulture) + " trials, "
                    + _Dimension.Errors.ToString(CultureInfo.InvariantCulture) + " errors, "
                    + _Dimension.NotApplicable.ToString(CultureInfo.InvariantCulture) + " not applicable");
            string reasons = _Dimension.Confidence.Reasons.Count > 0 ? "Why not higher: " + String.Join("; ", _Dimension.Confidence.Reasons) : "Confidence reasons: none";
            return new List<StyledText> { line, Text.From(TuiText.Plain(reasons)) };
        }

        /// <summary>
        /// The failing required checks of a case, as distinct ids.
        /// </summary>
        /// <param name="c">Case.</param>
        /// <returns>Comma-separated ids, or the reason for a case that was not graded.</returns>
        public static string FailingChecks(CaseResult c)
        {
            ArgumentNullException.ThrowIfNull(c);
            if (c.Status != "graded") return TuiText.Plain(c.Reason ?? "");
            List<string> ids = c.Trials
                .SelectMany(t => t.Checks)
                .Where(k => k.Required && k.Status == CheckStatusEnum.Failed)
                .Select(k => k.Id)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            int errors = c.Trials.Count(t => t.Status == TrialStatusEnum.Error);
            string text = String.Join(", ", ids);
            if (errors > 0) text = (text.Length > 0 ? text + "; " : "") + errors.ToString(CultureInfo.InvariantCulture) + " errored trial(s)";
            return text;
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

        private static HeatMap BuildGrid(GridResult grid)
        {
            List<string> rows = grid.Cells.Select(c => c.Row).Distinct().ToList();
            List<string> cols = grid.Cells.Select(c => c.Column).Distinct().ToList();
            double[,] values = new double[rows.Count, cols.Count];
            foreach (GridCell cell in grid.Cells)
                values[rows.IndexOf(cell.Row), cols.IndexOf(cell.Column)] = cell.Compliance ?? 0;
            HeatMap map = new HeatMap
            {
                LevelCount = 5,
                LevelGlyphs = new[] { "·", "░", "▒", "▓", "█" },
                ShowLegend = true,
                LegendLowText = "0",
                LegendHighText = "1",
                CellWidth = 3
            };
            map.SetCells(values);
            map.SetRange(0, 1);
            map.SetRowLabels(rows);
            map.SetColumnLabels(cols);
            return map;
        }
    }
}

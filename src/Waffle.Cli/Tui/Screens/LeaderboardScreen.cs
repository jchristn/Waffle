namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Shell;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Ranking;
    using Waffle.Reporting;

    /// <summary>
    /// The models with a range of ranks, or the reason why they have none, and a heat map of models by dimensions. Sort by
    /// any dimension, keep only reports whose settings compare, and open a report or one of its dimensions.
    /// </summary>
    public class LeaderboardScreen : ITuiScreen, IScreenKeys
    {
        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly LinesView _Info;
        private readonly DataTable<ReportSummary> _Table;
        private readonly KeyedWidget _Keyed;
        private readonly HeatMap _Map;
        private List<ReportSummary> _Rows = new List<ReportSummary>();
        private List<string> _Dimensions = new List<string>();
        private int _Sort = -1;
        private bool _ComparableOnly = false;
        private bool _CompleteOnly = true;
        private bool _Subscribed = false;
        private string _InfoText = "";
        private readonly Dictionary<string, RankingRun> _Runs = new Dictionary<string, RankingRun>(StringComparer.Ordinal);
        private readonly HashSet<string> _Asked = new HashSet<string>(StringComparer.Ordinal);
        private Dictionary<string, RankedModel> _Ranked = new Dictionary<string, RankedModel>(StringComparer.Ordinal);

        /// <inheritdoc />
        public string Title
        {
            get { return "Leaderboard"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The ranking, best first under the current sort.
        /// </summary>
        public IReadOnlyList<ReportSummary> Rows
        {
            get { return _Rows; }
        }

        /// <summary>
        /// The dimensions shown in the heat map, after the overall column.
        /// </summary>
        public IReadOnlyList<string> Dimensions
        {
            get { return _Dimensions; }
        }

        /// <summary>
        /// The sort: "overall" or a dimension id.
        /// </summary>
        public string SortName
        {
            get { return _Sort < 0 || _Sort >= _Dimensions.Count ? "overall" : _Dimensions[_Sort]; }
        }

        /// <summary>
        /// True when only reports with the most common seed, depth and selection are ranked.
        /// </summary>
        public bool ComparableOnly
        {
            get { return _ComparableOnly; }
        }

        /// <summary>
        /// True when incomplete reports are left out (the default).
        /// </summary>
        public bool CompleteOnly
        {
            get { return _CompleteOnly; }
        }

        /// <summary>
        /// The ranking table.
        /// </summary>
        public DataTable<ReportSummary> Table
        {
            get { return _Table; }
        }

        /// <summary>
        /// The heat map: one row per model, the overall column then one column per dimension.
        /// </summary>
        public HeatMap Map
        {
            get { return _Map; }
        }

        /// <summary>
        /// The last background action, for tests to await.
        /// </summary>
        public Task Pending { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// The last read of the reports that the ranks need, for tests to await.
        /// </summary>
        public Task Reading { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Create the screen.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public LeaderboardScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Info = new LinesView();

            DataColumn<ReportSummary> rank = TuiColumns.Fixed<ReportSummary>("Rank", RankText, false, 8);
            rank.Alignment = CellAlignment.Right;
            DataColumn<ReportSummary> sorted = TuiColumns.Fixed<ReportSummary>("Sorted", r => TuiText.Score(SortScore(r)), false, 8);
            sorted.Alignment = CellAlignment.Right;
            sorted.CellStyle = r => ResultsActions.ScoreStyle(SortScore(r));
            DataColumn<ReportSummary> overall = TuiColumns.Fixed<ReportSummary>("Overall", r => TuiText.Score(r.Overall), false, 8);
            overall.Alignment = CellAlignment.Right;
            overall.CellStyle = r => ResultsActions.ScoreStyle(r.Overall);
            _Table = new DataTable<ReportSummary>()
                .Column(rank)
                .Column(TuiColumns.Of<ReportSummary>("Model", r => r.Model, false, 2, 10))
                .Column(sorted)
                .Column(overall)
                .Column(TuiColumns.Fixed<ReportSummary>("95% interval", r => TuiText.Interval(r.OverallLow, r.OverallHigh), false, 15))
                .Column(TuiColumns.Fixed<ReportSummary>("Date (UTC)", r => TuiText.Date(r.StartedUtc), false, 17))
                .Column(TuiColumns.Of<ReportSummary>("Group, or why no rank", Note, false, 3, 18));
            _Table.EmptyText = "No reports to rank. Run an evaluation (Ctrl+N).";
            _Table.RowActivated += i => Open(null);
            _Keyed = new KeyedWidget(_Table)
                .On("s", "Sort", NextSort)
                .On("shift+s", "Previous sort", PreviousSort)
                .On("a", "Comparable only", ToggleComparable)
                .On("i", "Incomplete", ToggleComplete)
                .On("c", "Compare top two", CompareTopTwo)
                .On("t", "Trends", Trends);

            _Map = new HeatMap
            {
                IsSelectable = true,
                IsFocusStop = true,
                CellWidth = 3,
                CellGap = 1,
                SpanColumnLabels = false,
                ShowSelectionDescription = true,
                Palette = HeatMapPalette.Green
            };
            _Map.CellDescription = Describe;
            _Map.CellActivated += (s, e) => OpenCell();

            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Info), StackSize.Fixed(2))
                .Add(Pad.Of(_Keyed), StackSize.Weighted(1, 4), "Ranking (latest report per model)")
                .Add(Pad.Of(_Map), StackSize.Weighted(1, 5), "Models by dimension");
            Reload();
        }

        /// <inheritdoc />
        public void OnShown()
        {
            if (!_Subscribed)
            {
                _Shell.Reports.Changed += OnReportsChanged;
                _Subscribed = true;
            }
            Reload();
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            return false;
        }

        /// <inheritdoc />
        public List<KeyValuePair<string, string>> ScreenKeys()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Enter", "Open the report (in the heat map: the dimension)"),
                new KeyValuePair<string, string>("s, S", "Sort by the next or previous dimension (overall first)"),
                new KeyValuePair<string, string>("a", "Rank only reports with the same seed, depth and selection"),
                new KeyValuePair<string, string>("i", "Include or leave out incomplete reports"),
                new KeyValuePair<string, string>("c", "Compare the top two models"),
                new KeyValuePair<string, string>("t", "Trends of the selected model"),
                new KeyValuePair<string, string>("Arrows", "In the heat map: move between models and dimensions")
            };
        }

        /// <summary>
        /// Sort by the next dimension (overall, then each dimension).
        /// </summary>
        public void NextSort()
        {
            _Sort = _Sort + 1 >= _Dimensions.Count ? -1 : _Sort + 1;
            Rank();
        }

        /// <summary>
        /// Sort by the previous dimension.
        /// </summary>
        public void PreviousSort()
        {
            _Sort = _Sort < 0 ? _Dimensions.Count - 1 : _Sort - 1;
            Rank();
        }

        /// <summary>
        /// Sort by a dimension, or by overall when the id is null or unknown.
        /// </summary>
        /// <param name="dimension">Dimension id, or null.</param>
        public void SortBy(string? dimension)
        {
            _Sort = dimension == null ? -1 : _Dimensions.IndexOf(dimension);
            Rank();
        }

        /// <summary>
        /// Rank only comparable reports, or all latest reports.
        /// </summary>
        public void ToggleComparable()
        {
            _ComparableOnly = !_ComparableOnly;
            Reload();
        }

        /// <summary>
        /// Include or leave out incomplete reports.
        /// </summary>
        public void ToggleComplete()
        {
            _CompleteOnly = !_CompleteOnly;
            Reload();
        }

        private void OnReportsChanged()
        {
            if (!ReferenceEquals(_Shell.Current, this))
            {
                _Shell.Reports.Changed -= OnReportsChanged;
                _Subscribed = false;
                return;
            }
            Reload();
        }

        private void Reload()
        {
            string? sortName = _Sort >= 0 ? SortName : null;
            List<ReportSummary> latest = _Shell.Reports.LatestPerModel(_CompleteOnly);
            string? warning = ResultsActions.SettingsWarning(latest);
            if (_ComparableOnly && latest.Count > 0)
            {
                string key = latest.GroupBy(r => r.ComparableKey, StringComparer.Ordinal)
                    .OrderByDescending(g => g.Count()).ThenByDescending(g => g.Max(r => r.StartedUtc)).First().Key;
                latest = latest.Where(r => String.Equals(r.ComparableKey, key, StringComparison.Ordinal)).ToList();
            }
            _Rows = latest;
            _Dimensions = _Rows.SelectMany(r => r.Dimensions.Select(d => d.Id)).Distinct(StringComparer.Ordinal).ToList();
            _Sort = sortName == null ? -1 : _Dimensions.IndexOf(sortName);

            string info;
            if (_Rows.Count == 0) info = _Shell.Reports.Items.Count == 0 ? "No reports yet." : "No complete reports. Press i to include incomplete ones.";
            else if (_ComparableOnly) info = _Rows.Count.ToString(CultureInfo.InvariantCulture) + " model(s) with the same seed, depth and selection. Press a to show all.";
            else if (warning != null) info = warning;
            else info = _Rows.Count.ToString(CultureInfo.InvariantCulture) + " model(s); settings match.";
            if (!_CompleteOnly) info += " Incomplete reports included.";
            _InfoText = info;
            Rank();
        }

        private void Rank()
        {
            ReportSummary? selected = _Table.SelectedRow;
            Compare();
            _Rows = _Rows.OrderBy(r => _Ranked.TryGetValue(r.RunId, out RankedModel? ranked) && ranked.Pool > 0 ? ranked.Pool : Int32.MaxValue).ThenByDescending(r => (_Ranked.GetValueOrDefault(r.RunId)?.Score ?? SortScore(r)) ?? -1.0).ThenBy(r => r.Model, StringComparer.OrdinalIgnoreCase).ToList();
            _Table.Bind(_Rows);
            if (selected != null)
            {
                int i = _Rows.FindIndex(r => String.Equals(r.Path, selected.Path, StringComparison.Ordinal));
                if (i >= 0) _Table.Select(i);
            }
            int columns = _Dimensions.Count + 1;
            double[,] cells = new double[_Rows.Count, columns];
            for (int r = 0; r < _Rows.Count; r++)
            {
                cells[r, 0] = _Rows[r].Overall ?? double.NaN;
                for (int c = 0; c < _Dimensions.Count; c++)
                {
                    DimensionSummary? d = _Rows[r].Dimension(_Dimensions[c]);
                    cells[r, c + 1] = d == null || d.Score == null ? double.NaN : d.Score.Value;
                }
            }
            _Map.SetCells(cells);
            _Map.SetRange(0.5, 1);
            _Map.SetRowLabels(_Rows.Select(r => TuiText.Truncate(r.Model, 18)));
            List<string> labels = new List<string> { "all" };
            labels.AddRange(_Dimensions.Select(Abbreviate));
            _Map.SetColumnLabels(labels);
            _Info.SetText(new[] { "Sorted by " + SortName + " (s to change)." + (_Rows.Any(IsReading) ? " Reading the reports for the ranks." : _Rows.Count > 0 && _Ranked.Values.All(m => m.RankFrom == null) ? " No model qualifies for a rank: evaluate each with waffle run --run-profile ranking." : " Models of one group cannot be told apart.") + (_Rows.Count > 1 && !_ComparableOnly && _InfoText.StartsWith("Settings differ", StringComparison.Ordinal) ? " Press a for comparable reports only." : ""), _InfoText });
        }

        /// <summary>
        /// A three-letter column label of a dimension id.
        /// </summary>
        /// <param name="id">Dimension id.</param>
        /// <returns>Label.</returns>
        public static string Abbreviate(string id)
        {
            ArgumentNullException.ThrowIfNull(id);
            return id.Length <= 3 ? id : id.Substring(0, 3);
        }

        /// <summary>
        /// The rank of a row under the current sort: a number, a range such as "2 to 5", or a hyphen.
        /// </summary>
        /// <param name="row">Row. Not null.</param>
        /// <returns>Text.</returns>
        public string RankText(ReportSummary row)
        {
            ArgumentNullException.ThrowIfNull(row);
            return _Ranked.TryGetValue(row.RunId, out RankedModel? ranked) ? RankingWriter.RankText(ranked) : "-";
        }

        /// <summary>
        /// The groups of a row, or why it has no rank.
        /// </summary>
        /// <param name="row">Row. Not null.</param>
        /// <returns>Text.</returns>
        public string Note(ReportSummary row)
        {
            ArgumentNullException.ThrowIfNull(row);
            if (!_Runs.ContainsKey(row.Path)) return IsReading(row) ? "..." : "The report cannot be read.";
            if (!_Ranked.TryGetValue(row.RunId, out RankedModel? ranked)) return "";
            return ranked.RankFrom == null ? String.Join(" ", ranked.Reasons.Select(r => r.Text)) : String.Join(", ", ranked.Groups.Select(g => g.ToString(CultureInfo.InvariantCulture))) + (ranked.NotMeasured.Count > 0 ? " (not measured: " + String.Join(", ", ranked.NotMeasured) + ")" : "")
                + (ranked.CasesTooLong > 0 ? " (" + ranked.CasesTooLong.ToString(CultureInfo.InvariantCulture) + " long cases did not fit)" : "");
        }

        private bool IsReading(ReportSummary row)
        {
            return !_Runs.ContainsKey(row.Path) && !Reading.IsCompleted;
        }

        // The list of reports has no cases. They are read in the background, and the ranks follow.
        private void ReadRuns()
        {
            List<ReportSummary> missing = new List<ReportSummary>();
            foreach (ReportSummary row in _Rows.Where(r => !_Runs.ContainsKey(r.Path)))
            {
                EvaluationReport? cached = _Shell.Reports.TryGetCached(row.Path);
                if (cached != null) _Runs[row.Path] = RankingRun.From(cached);
                else if (_Asked.Add(row.Path)) missing.Add(row);
            }
            if (missing.Count > 0) Reading = ReadAsync(Reading, missing, CancellationToken.None);
        }

        private async Task ReadAsync(Task before, List<ReportSummary> rows, CancellationToken token)
        {
            await before.ConfigureAwait(false);
            Dictionary<string, RankingRun> read = new Dictionary<string, RankingRun>(StringComparer.Ordinal);
            foreach (ReportSummary row in rows)
            {
                EvaluationReport? report = await _Shell.Reports.GetReportAsync(row, token).ConfigureAwait(false);
                if (report != null) read[row.Path] = RankingRun.From(report);
            }
            _Shell.Post(() =>
            {
                foreach (KeyValuePair<string, RankingRun> run in read) _Runs[run.Key] = run.Value;
                Rank();
            });
        }

        private void Compare()
        {
            ReadRuns();
            RankingOptions options = new RankingOptions();
            if (_Sort >= 0 && _Sort < _Dimensions.Count) options.Dimensions = new List<string> { _Dimensions[_Sort] };
            RankingResult result = ModelRanker.Rank(_Rows.Where(r => _Runs.ContainsKey(r.Path)).Select(r => _Runs[r.Path]), options);
            _Ranked = result.Models.GroupBy(m => m.RunId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        }

        private double? SortScore(ReportSummary r)
        {
            if (_Sort < 0 || _Sort >= _Dimensions.Count) return r.Overall;
            DimensionSummary? d = r.Dimension(_Dimensions[_Sort]);
            return d == null ? null : d.Score;
        }

        private string? Describe(int row, int column)
        {
            if (row < 0 || row >= _Rows.Count) return null;
            ReportSummary r = _Rows[row];
            if (column <= 0) return r.Model + " overall " + TuiText.Score(r.Overall) + " " + TuiText.Interval(r.OverallLow, r.OverallHigh);
            if (column - 1 >= _Dimensions.Count) return null;
            DimensionSummary? d = r.Dimension(_Dimensions[column - 1]);
            if (d == null) return r.Model + " " + _Dimensions[column - 1] + ": not run";
            return r.Model + " " + d.Id + " " + TuiText.Score(d.Score) + " " + TuiText.Interval(d.Low, d.High) + " (" + d.Label + ", " + d.Cases.ToString(CultureInfo.InvariantCulture) + " cases)";
        }

        private void OpenCell()
        {
            if (!_Map.HasSelection || _Map.SelectedRow < 0 || _Map.SelectedRow >= _Rows.Count) return;
            int column = _Map.SelectedColumn;
            string? dimension = column >= 1 && column - 1 < _Dimensions.Count ? _Dimensions[column - 1] : null;
            Pending = ResultsActions.OpenAsync(_Shell, _Rows[_Map.SelectedRow], dimension, null);
        }

        private void Open(string? dimension)
        {
            ReportSummary? r = _Table.SelectedRow;
            if (r != null) Pending = ResultsActions.OpenAsync(_Shell, r, dimension, null);
        }

        private void CompareTopTwo()
        {
            if (_Rows.Count < 2)
            {
                _Shell.Notify("Two models are needed to compare.", TUIKit.Modals.NotificationSeverity.Warning);
                return;
            }
            Pending = ResultsActions.CompareAsync(_Shell, _Rows[1], _Rows[0]);
        }

        private void Trends()
        {
            ReportSummary? r = _Table.SelectedRow;
            if (r == null) return;
            _Shell.Navigate(ShellSetup.RouteIds.Trends);
            _Shell.Replace(new TrendsScreen(_Shell, r.Model));
        }
    }
}

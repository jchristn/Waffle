namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Shell;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// Every report in the results folder: filter, sort, mark, and open, compare, replay, export or delete.
    /// </summary>
    public class ReportsScreen : ITuiScreen, IScreenKeys
    {
        private static readonly string[] _SortNames = new[] { "date", "model", "overall", "label" };

        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly TextField _Filter;
        private readonly LinesView _Status;
        private readonly DataTable<ReportSummary> _Table;
        private readonly KeyedWidget _Keyed;
        private List<ReportSummary> _Rows = new List<ReportSummary>();
        private int _Sort = 0;
        private bool _Descending = true;
        private bool _Subscribed = false;

        /// <inheritdoc />
        public string Title
        {
            get { return "Reports"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The table.
        /// </summary>
        public DataTable<ReportSummary> Table
        {
            get { return _Table; }
        }

        /// <summary>
        /// The filter box.
        /// </summary>
        public TextField Filter
        {
            get { return _Filter; }
        }

        /// <summary>
        /// The rows shown, after filter and sort.
        /// </summary>
        public IReadOnlyList<ReportSummary> Rows
        {
            get { return _Rows; }
        }

        /// <summary>
        /// The sort: date, model, overall or label.
        /// </summary>
        public string SortName
        {
            get { return _SortNames[_Sort]; }
        }

        /// <summary>
        /// True when sorted in descending order.
        /// </summary>
        public bool Descending
        {
            get { return _Descending; }
        }

        /// <summary>
        /// The last background action (open, compare, replay, export), for tests to await.
        /// </summary>
        public Task Pending { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Create the screen.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public ReportsScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;

            _Filter = new TextField { Placeholder = "Filter by model, label, depth, seed or dimension" };
            _Filter.ValueChanged += (s, e) => Apply();
            _Filter.Submitted += (s, e) => FocusTable();
            _Status = new LinesView();

            _Table = new DataTable<ReportSummary>()
                .Column(TuiColumns.Fixed<ReportSummary>("Date (UTC)", r => TuiText.Date(r.StartedUtc), false, 17))
                .Column(TuiColumns.Of<ReportSummary>("Model", r => r.Model, false, 3, 10))
                .Column(ScoreColumn())
                .Column(TuiColumns.Fixed<ReportSummary>("Done", r => r.Complete ? "yes" : "no", false, 5))
                .Column(TuiColumns.Of<ReportSummary>("Label", r => r.Label, false, 2, 6))
                .Column(TuiColumns.Fixed<ReportSummary>("Depth", r => r.Depth, false, 9))
                .Column(TuiColumns.Fixed<ReportSummary>("Seed", r => r.Seed.ToString(CultureInfo.InvariantCulture), false, 7))
                .Column(TuiColumns.Of<ReportSummary>("Weakest", r => r.Weakest, false, 3, 10));
            _Table.MultiSelect = true;
            _Table.KeySelector = r => r.Path;
            _Table.EmptyText = "No reports. Run an evaluation (Ctrl+N) or open a report file (Ctrl+O).";
            _Table.RowActivated += i => Open();
            _Table.MarkedChanged += (s, e) => UpdateStatus();

            _Keyed = new KeyedWidget(_Table)
                .On("/", "Filter", FocusFilter)
                .On("s", "Sort", NextSort)
                .On("shift+s", "Reverse", Reverse)
                .On("c", "Compare", Compare)
                .On("t", "Trends", Trends)
                .On("p", "Replay", Replay)
                .On("e", "Export", Export)
                .On("d", "Delete", Delete)
                .On("delete", "Delete", Delete, false);

            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Filter), StackSize.Fixed(1), "Filter (/)")
                .Add(Pad.Of(_Keyed), StackSize.Weighted(1, 3), "Reports")
                .Add(Pad.Of(_Status), StackSize.Fixed(1));
            Apply();
        }

        /// <inheritdoc />
        public void OnShown()
        {
            if (!_Subscribed)
            {
                _Shell.Reports.Changed += OnReportsChanged;
                _Subscribed = true;
            }
            Apply();
            FocusTable();
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            if (_Filter.IsFocused)
            {
                if (_Filter.Value.Length > 0) _Filter.Value = "";
                FocusTable();
                return true;
            }
            return false;
        }

        /// <inheritdoc />
        public List<KeyValuePair<string, string>> ScreenKeys()
        {
            List<KeyValuePair<string, string>> keys = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Enter", "Open the report"),
                new KeyValuePair<string, string>("Space", "Mark or unmark a report"),
                new KeyValuePair<string, string>("/", "Filter; Enter or Esc returns to the table")
            };
            keys.Add(new KeyValuePair<string, string>("s", "Sort by date, model, overall or label"));
            keys.Add(new KeyValuePair<string, string>("S", "Reverse the sort"));
            keys.Add(new KeyValuePair<string, string>("c", "Compare the two marked reports (or the marked one and the selected one)"));
            keys.Add(new KeyValuePair<string, string>("t", "Trends of the selected model"));
            keys.Add(new KeyValuePair<string, string>("p", "Replay: re-grade the transcripts without calling the model"));
            keys.Add(new KeyValuePair<string, string>("e", "Export Markdown next to the JSON"));
            keys.Add(new KeyValuePair<string, string>("d, Delete", "Delete the marked or selected reports"));
            return keys;
        }

        /// <summary>
        /// Focus the filter box.
        /// </summary>
        public void FocusFilter()
        {
            _Root.Focus(Pad.Of(_Filter));
        }

        /// <summary>
        /// Focus the table.
        /// </summary>
        public void FocusTable()
        {
            _Root.Focus(Pad.Of(_Keyed));
        }

        /// <summary>
        /// Sort by the next key: date, model, overall, label.
        /// </summary>
        public void NextSort()
        {
            _Sort = (_Sort + 1) % _SortNames.Length;
            _Descending = _Sort == 0 || _Sort == 2;
            Apply();
        }

        /// <summary>
        /// Reverse the sort.
        /// </summary>
        public void Reverse()
        {
            _Descending = !_Descending;
            Apply();
        }

        /// <summary>
        /// Reports to act on: the marked ones, or the selected one.
        /// </summary>
        /// <returns>Reports.</returns>
        public List<ReportSummary> Targets()
        {
            List<ReportSummary> marked = _Table.MarkedRows.ToList();
            if (marked.Count > 0) return marked;
            ReportSummary? selected = _Table.SelectedRow;
            return selected == null ? new List<ReportSummary>() : new List<ReportSummary> { selected };
        }

        private static DataColumn<ReportSummary> ScoreColumn()
        {
            DataColumn<ReportSummary> c = TuiColumns.Fixed<ReportSummary>("Overall", r => TuiText.Score(r.Overall), false, 8);
            c.Alignment = CellAlignment.Right;
            c.CellStyle = r => ResultsActions.ScoreStyle(r.Overall);
            return c;
        }

        private void OnReportsChanged()
        {
            if (!ReferenceEquals(_Shell.Current, this))
            {
                _Shell.Reports.Changed -= OnReportsChanged;
                _Subscribed = false;
                return;
            }
            Apply();
        }

        private void Apply()
        {
            IEnumerable<ReportSummary> rows = _Shell.Reports.Items.Where(r => ResultsActions.Matches(r, _Filter.Value));
            Func<ReportSummary, IComparable> key = _Sort switch
            {
                1 => r => r.Model.ToLowerInvariant(),
                2 => r => r.Overall ?? -1.0,
                3 => r => r.Label.ToLowerInvariant(),
                _ => r => r.StartedUtc
            };
            rows = _Descending ? rows.OrderByDescending(key).ThenByDescending(r => r.StartedUtc) : rows.OrderBy(key).ThenByDescending(r => r.StartedUtc);
            _Rows = rows.ToList();
            ReportSummary? selected = _Table.SelectedRow;
            _Table.Bind(_Rows);
            if (selected != null)
            {
                int i = _Rows.FindIndex(r => String.Equals(r.Path, selected.Path, StringComparison.Ordinal));
                if (i >= 0) _Table.Select(i);
            }
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            int total = _Shell.Reports.Items.Count;
            string text = _Rows.Count.ToString(CultureInfo.InvariantCulture) + " of " + total.ToString(CultureInfo.InvariantCulture)
                + ", by " + SortName + (_Descending ? " desc" : " asc");
            if (_Table.MarkedCount > 0) text += ", " + _Table.MarkedCount.ToString(CultureInfo.InvariantCulture) + " marked";
            if (_Shell.Reports.Loading) text += ", loading";
            string? unreadable = _Shell.Reports.UnreadableNote();
            if (unreadable != null) text += "; " + unreadable;
            _Status.SetText(new[] { text });
        }

        private void Open()
        {
            ReportSummary? r = _Table.SelectedRow;
            if (r != null) Pending = ResultsActions.OpenAsync(_Shell, r, null, null);
        }

        private void Compare()
        {
            List<ReportSummary> marked = _Table.MarkedRows.ToList();
            ReportSummary? selected = _Table.SelectedRow;
            if (marked.Count == 1 && selected != null && !ReferenceEquals(marked[0], selected)) marked.Add(selected);
            if (marked.Count != 2)
            {
                _Shell.Notify("Mark two reports with Space to compare them, or use Compare (g c).", NotificationSeverity.Warning);
                return;
            }
            List<ReportSummary> ordered = marked.OrderBy(r => r.StartedUtc).ToList();
            Pending = ResultsActions.CompareAsync(_Shell, ordered[0], ordered[1]);
        }

        private void Trends()
        {
            ReportSummary? r = _Table.SelectedRow;
            if (r == null) return;
            _Shell.Navigate(ShellSetup.RouteIds.Trends);
            _Shell.Replace(new TrendsScreen(_Shell, r.Model));
        }

        private void Replay()
        {
            ReportSummary? r = _Table.SelectedRow;
            if (r != null) Pending = ResultsActions.ReplayAsync(_Shell, r);
        }

        private void Export()
        {
            List<ReportSummary> targets = Targets();
            if (targets.Count < 1) return;
            Pending = Task.WhenAll(targets.Select(t => ResultsActions.ExportMarkdownAsync(_Shell, t)).ToArray());
        }

        private void Delete()
        {
            List<ReportSummary> targets = Targets();
            if (targets.Count < 1) return;
            string what = targets.Count == 1 ? targets[0].Describe() : targets.Count.ToString(CultureInfo.InvariantCulture) + " reports";
            Pending = _Shell.ConfirmAsync("Delete " + what + "? This removes the .json and .md files.", "Delete", "Keep").ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && t.Result) _Shell.Post(() => DeleteNow(targets));
            }, TaskScheduler.Default);
        }

        /// <summary>
        /// Delete reports without asking (the confirmed part of Delete).
        /// </summary>
        /// <param name="targets">Reports.</param>
        /// <returns>The number deleted.</returns>
        public int DeleteNow(List<ReportSummary> targets)
        {
            ArgumentNullException.ThrowIfNull(targets);
            int deleted = 0;
            foreach (ReportSummary t in targets)
            {
                string? error = _Shell.Reports.Delete(t);
                if (error != null) _Shell.Notify("Could not delete " + t.Path + ": " + error, NotificationSeverity.Error);
                else deleted++;
            }
            if (deleted > 0) _Shell.Notify("Deleted " + deleted.ToString(CultureInfo.InvariantCulture) + " report(s).", NotificationSeverity.Success);
            return deleted;
        }
    }
}

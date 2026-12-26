namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Shell;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// The first screen. With no reports: the banner and how to get started. Otherwise: a strip of key numbers, the
    /// top of the leaderboard, recent reports, the weakest dimensions across the latest reports and quick actions.
    /// </summary>
    public class DashboardScreen : ITuiScreen, IScreenKeys
    {
        /// <summary>
        /// Rows of the leaderboard panel.
        /// </summary>
        public const int TopModels = 5;

        /// <summary>
        /// Rows of the recent reports panel.
        /// </summary>
        public const int RecentReports = 10;

        /// <summary>
        /// Bars of the weakest dimensions chart.
        /// </summary>
        public const int WeakestDimensions = 5;

        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _EmptyRoot;
        private readonly FramedStack _DataRoot;
        private readonly LinesView _Welcome;
        private readonly ListView<QuickAction> _EmptyActions;
        private readonly ListView<QuickAction> _Actions;
        private readonly LinesView _Kpis;
        private readonly DataTable<ReportSummary> _Top;
        private readonly DataTable<ReportSummary> _Recent;
        private readonly BarChart _Weakest;
        private List<ReportSummary> _TopRows = new List<ReportSummary>();
        private bool _Empty;
        private bool _Subscribed = false;
        private bool _Swapping = false;

        /// <inheritdoc />
        public string Title
        {
            get { return "Dashboard"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Empty ? _EmptyRoot : _DataRoot; }
        }

        /// <summary>
        /// True while the empty state (no reports) is shown.
        /// </summary>
        public bool IsEmpty
        {
            get { return _Empty; }
        }

        /// <summary>
        /// The leaderboard panel: the latest complete report of the best models.
        /// </summary>
        public DataTable<ReportSummary> Top
        {
            get { return _Top; }
        }

        /// <summary>
        /// The recent reports panel.
        /// </summary>
        public DataTable<ReportSummary> Recent
        {
            get { return _Recent; }
        }

        /// <summary>
        /// The quick actions of the current state.
        /// </summary>
        public ListView<QuickAction> Actions
        {
            get { return _Empty ? _EmptyActions : _Actions; }
        }

        /// <summary>
        /// The weakest dimensions: label and mean score across the latest report of each model, weakest first.
        /// </summary>
        public List<KeyValuePair<string, double>> Weakest { get; private set; } = new List<KeyValuePair<string, double>>();

        /// <summary>
        /// The last background action, for tests to await.
        /// </summary>
        public Task Pending { get; private set; } = Task.CompletedTask;

        /// <summary>
        /// Create the screen.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public DashboardScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;

            AsciiArtText banner = WaffleBanner.Create();
            int bannerHeight = WaffleBanner.Height();
            _Welcome = new LinesView();
            _EmptyActions = new ListView<QuickAction>(a => a.Display());
            _EmptyActions.SetItems(new[]
            {
                new QuickAction("New evaluation", "ctrl+n", () => _Shell.Run("file.new")),
                new QuickAction("Open report file", "ctrl+o", () => _Shell.Run("file.open")),
                new QuickAction("Models", "g m", () => _Shell.Navigate(ShellSetup.RouteIds.Models)),
                new QuickAction("Settings", "g s", () => _Shell.Navigate(ShellSetup.RouteIds.Settings)),
                new QuickAction("Keys", "f1", () => _Shell.ShowHelp())
            });
            _EmptyActions.ItemActivated += i => RunAction(_EmptyActions);
            _EmptyRoot = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(banner), StackSize.Fixed(bannerHeight), "Welcome to Waffle " + TuiText.Version)
                .Add(Pad.Of(_Welcome), StackSize.Fixed(4), "Get started")
                .Add(Pad.Of(_EmptyActions), StackSize.Weighted(1, 3), "Actions");

            _Kpis = new LinesView();
            _Top = new DataTable<ReportSummary>()
                .Column(TuiColumns.Fixed<ReportSummary>("#", r => (_TopRows.IndexOf(r) + 1).ToString(CultureInfo.InvariantCulture), false, 3))
                .Column(TuiColumns.Of<ReportSummary>("Model", r => r.Model, false, 3, 10))
                .Column(Score())
                .Column(TuiColumns.Of<ReportSummary>("Weakest", r => r.Weakest, false, 3, 18));
            _Top.EmptyText = "No complete reports yet.";
            _Top.RowActivated += i => Open(_Top);
            _Actions = new ListView<QuickAction>(a => a.Display());
            _Actions.SetItems(new[]
            {
                new QuickAction("New evaluation", "ctrl+n", () => _Shell.Run("file.new")),
                new QuickAction("Reports", "g r", () => _Shell.Navigate(ShellSetup.RouteIds.Reports)),
                new QuickAction("Leaderboard", "g l", () => _Shell.Navigate(ShellSetup.RouteIds.Leaderboard)),
                new QuickAction("Compare", "g c", () => _Shell.Navigate(ShellSetup.RouteIds.Compare)),
                new QuickAction("Trends", "g t", () => _Shell.Navigate(ShellSetup.RouteIds.Trends)),
                new QuickAction("Runs", "g u", () => _Shell.Navigate(ShellSetup.RouteIds.Runs))
            });
            _Actions.ItemActivated += i => RunAction(_Actions);
            _Recent = new DataTable<ReportSummary>()
                .Column(TuiColumns.Fixed<ReportSummary>("Date (UTC)", r => TuiText.Date(r.StartedUtc), false, 17))
                .Column(TuiColumns.Of<ReportSummary>("Model", r => r.Model, false, 3, 10))
                .Column(TuiColumns.Of<ReportSummary>("Label", r => r.Label, false, 1, 5))
                .Column(Score());
            _Recent.EmptyText = "No reports yet.";
            _Recent.RowActivated += i => Open(_Recent);
            _Weakest = new BarChart { ValueFormatter = v => TuiText.Score(v) };

            FramedStack middle = new FramedStack(SplitOrientation.Horizontal)
                .Add(Pad.Of(_Top), StackSize.Weighted(2, 30), "Leaderboard (g l)")
                .Add(Pad.Of(_Actions), StackSize.Weighted(1, 26), "Quick actions");
            FramedStack bottom = new FramedStack(SplitOrientation.Horizontal)
                .Add(Pad.Of(_Recent), StackSize.Weighted(2, 30), "Recent reports (g r)")
                .Add(Pad.Of(_Weakest), StackSize.Weighted(1, 26), "Weakest dimensions");
            _DataRoot = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Kpis), StackSize.Fixed(3))
                .Add(Pad.Of(middle), StackSize.Fixed(TopModels + 1))
                .Add(Pad.Of(bottom), StackSize.Weighted(1, 4));

            Refresh();
        }

        /// <inheritdoc />
        public void OnShown()
        {
            if (!_Subscribed)
            {
                _Shell.Reports.Changed += OnReportsChanged;
                _Shell.Runs.Changed += OnRunChanged;
                _Subscribed = true;
            }
            if (!_Swapping) Refresh();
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
                new KeyValuePair<string, string>("Tab", "Move between the panels"),
                new KeyValuePair<string, string>("Enter", "Open the report or run the action")
            };
        }

        /// <summary>
        /// Rebuild the panels from the report index and the runs. Switches between the empty and the full state.
        /// </summary>
        public void Refresh()
        {
            IReadOnlyList<ReportSummary> items = _Shell.Reports.Items;
            bool empty = items.Count == 0;
            if (empty) FillWelcome();
            else FillData(items);
            if (empty != _Empty)
            {
                _Empty = empty;
                if (ReferenceEquals(_Shell.Current, this))
                {
                    _Swapping = true;
                    try
                    {
                        _Shell.Replace(this);
                    }
                    finally
                    {
                        _Swapping = false;
                    }
                }
            }
        }

        private static DataColumn<ReportSummary> Score()
        {
            DataColumn<ReportSummary> c = TuiColumns.Fixed<ReportSummary>("Overall", r => TuiText.Score(r.Overall), false, 8);
            c.Alignment = CellAlignment.Right;
            c.CellStyle = r => ResultsActions.ScoreStyle(r.Overall);
            return c;
        }

        private void FillWelcome()
        {
            string dir = TuiText.ShortPath(_Shell.Context.ResultsDirectory, _Shell.Context.Options.Env.CurrentDirectory);
            List<string> lines = new List<string>();
            if (_Shell.Reports.Loading && !_Shell.Reports.Loaded) lines.Add("Loading reports from " + dir + "...");
            else lines.Add("No reports in " + dir + " yet." + (_Shell.Reports.UnreadableNote() == null ? "" : " " + _Shell.Reports.UnreadableNote() + "."));
            lines.Add("Ctrl+N  New evaluation: pick models and a depth.");
            lines.Add("Ctrl+O  Open a report file.");
            lines.Add("Ctrl+K  Palette   Ctrl+B  Sidebar   F1  Keys");
            _Welcome.SetText(lines);
        }

        private void FillData(IReadOnlyList<ReportSummary> items)
        {
            List<ReportSummary> latest = _Shell.Reports.LatestPerModel(true);
            int models = _Shell.Reports.Models().Count;
            ReportSummary newest = items[0];
            int running = _Shell.Runs.RunningCount;
            int queued = _Shell.Runs.QueuedCount;

            StyledText line1 = Text.From("Reports ").Dim().Append(Text.From(items.Count.ToString(CultureInfo.InvariantCulture)).Bold())
                .Append(Text.From("   Models ").Dim()).Append(Text.From(models.ToString(CultureInfo.InvariantCulture)).Bold())
                .Append(Text.From("   Runs ").Dim());
            if (running + queued == 0) line1 = line1.Append(Text.From("none active"));
            else line1 = line1.Append(Text.From(running.ToString(CultureInfo.InvariantCulture) + " running, " + queued.ToString(CultureInfo.InvariantCulture) + " queued").Yellow());

            Weakest = WeakestOf(latest);
            StyledText line2 = Text.From("Last report ").Dim().Append(Text.From(newest.Model + " " + TuiText.Score(newest.Overall) + " on " + TuiText.Date(newest.StartedUtc)))
                .Append(Text.From("   Best ").Dim());
            if (latest.Count > 0) line2 = line2.Append(Text.From(latest[0].Model + " " + TuiText.Score(latest[0].Overall)).Green());
            else line2 = line2.Append(Text.From("no complete report").Dim());
            StyledText line3 = Text.From("Weakest dimension ").Dim();
            if (Weakest.Count > 0) line3 = line3.Append(Text.From(Weakest[0].Key + " " + TuiText.Score(Weakest[0].Value)).Red());
            else line3 = line3.Append(Text.From("none").Dim());
            string? warning = ResultsActions.SettingsWarning(latest);
            if (warning != null) line3 = line3.Append(Text.From("   Settings differ across models").Yellow());
            string? unreadable = _Shell.Reports.UnreadableNote();
            if (unreadable != null) line1 = line1.Append(Text.From("   " + unreadable).Yellow());
            _Kpis.Lines = new List<StyledText> { line1, line2, line3 };

            _TopRows = latest.Take(TopModels).ToList();
            _Top.Bind(_TopRows);
            _Recent.Bind(items.Take(RecentReports).ToList());
            _Weakest.Clear();
            foreach (KeyValuePair<string, double> w in Weakest.Take(WeakestDimensions)) _Weakest.Add(w.Key, w.Value);
        }

        /// <summary>
        /// The mean score of each dimension across reports, weakest first.
        /// </summary>
        /// <param name="reports">Reports.</param>
        /// <returns>Dimension and mean score.</returns>
        public static List<KeyValuePair<string, double>> WeakestOf(IEnumerable<ReportSummary> reports)
        {
            ArgumentNullException.ThrowIfNull(reports);
            return reports.SelectMany(r => r.Dimensions)
                .Where(d => d.Score != null)
                .GroupBy(d => d.Id, StringComparer.Ordinal)
                .Select(g => new KeyValuePair<string, double>(g.Key, g.Average(d => d.Score!.Value)))
                .OrderBy(p => p.Value)
                .ThenBy(p => p.Key, StringComparer.Ordinal)
                .ToList();
        }

        private void OnReportsChanged()
        {
            if (!StillShown()) return;
            Refresh();
        }

        private void OnRunChanged(RunHandle run)
        {
            if (!StillShown()) return;
            if (!_Empty) Refresh();
        }

        private bool StillShown()
        {
            if (ReferenceEquals(_Shell.Current, this)) return true;
            _Shell.Reports.Changed -= OnReportsChanged;
            _Shell.Runs.Changed -= OnRunChanged;
            _Subscribed = false;
            return false;
        }

        private void RunAction(ListView<QuickAction> list)
        {
            QuickAction? a = list.SelectedItem;
            if (a != null) a.Action();
        }

        private void Open(DataTable<ReportSummary> table)
        {
            ReportSummary? r = table.SelectedRow;
            if (r != null) Pending = ResultsActions.OpenAsync(_Shell, r, null, ShellSetup.RouteIds.Reports);
        }
    }
}

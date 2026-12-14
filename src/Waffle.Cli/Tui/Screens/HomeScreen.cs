namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Home: recent reports from the results folder (model, date, label, overall, weakest dimension), saved subjects,
    /// and actions: new evaluation, open report, compare two reports, settings, quit.
    /// </summary>
    public class HomeScreen : ITuiScreen
    {
        private readonly WaffleTuiShell _Shell;
        private readonly FramedStack _Root;
        private readonly ListView<HomeAction> _Actions;
        private readonly ListView<string> _Subjects;
        private readonly DataTable<ReportSummary> _Reports;
        private List<ReportSummary> _Summaries = new List<ReportSummary>();

        /// <summary>
        /// Maximum recent reports listed. Default 50.
        /// </summary>
        public int MaxReports { get; set; } = 50;

        /// <inheritdoc />
        public string Title
        {
            get { return "Home"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The recent reports currently listed.
        /// </summary>
        public List<ReportSummary> Reports
        {
            get { return new List<ReportSummary>(_Summaries); }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public HomeScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;

            _Actions = new ListView<HomeAction>(a => a.Label);
            _Actions.SetItems(new[]
            {
                new HomeAction("New evaluation", () => NewEvaluation(null)),
                new HomeAction("Open report", () => _ = OpenReportAsync()),
                new HomeAction("Compare two reports", () => _ = CompareAsync()),
                new HomeAction("Settings", () => _Shell.Show(new SettingsScreen(_Shell))),
                new HomeAction("Quit", () => _Shell.App.Quit())
            });
            _Actions.ItemActivated += i =>
            {
                HomeAction? a = _Actions.SelectedItem;
                if (a != null) a.Run();
            };

            _Subjects = new ListView<string>(n => n);
            _Subjects.ItemActivated += i =>
            {
                string? name = _Subjects.SelectedItem;
                if (name == null) return;
                SubjectSpec? spec = _Shell.Context.Profiles.Get(name);
                if (spec != null) NewEvaluation(spec);
            };

            _Reports = new DataTable<ReportSummary>()
                .Column(TuiColumns.Of<ReportSummary>("Model", r => r.Model, true, 2, 10))
                .Column("Date (UTC)", r => TuiText.Date(r.StartedUtc), true)
                .Column("Label", r => r.Label, false)
                .Column("Overall", r => TuiText.Score(r.Overall) + (r.Complete ? "" : " (incomplete)"), true)
                .Column(TuiColumns.Of<ReportSummary>("Weakest", r => r.Weakest, false, 3, 12));
            _Reports.EmptyText = "No reports yet. Choose New evaluation to run one.";
            _Reports.RowActivated += i =>
            {
                ReportSummary? r = _Reports.SelectedRow;
                if (r != null && r.Report != null) _Shell.Show(new ReportScreen(_Shell, r.Report, r.Path));
            };

            FramedStack left = new FramedStack(SplitOrientation.Vertical)
                .Add(_Actions, StackSize.Fixed(7), "Actions")
                .Add(_Subjects, StackSize.Weighted(1, 3), "Saved subjects");
            _Root = new FramedStack(SplitOrientation.Horizontal)
                .Add(left, StackSize.Weighted(1, 24))
                .Add(_Reports, StackSize.Weighted(3, 40), "Recent reports");
        }

        /// <summary>
        /// Replace the recent reports list.
        /// </summary>
        /// <param name="summaries">Summaries. Not null.</param>
        /// <exception cref="ArgumentNullException">Summaries is null.</exception>
        public void SetReports(List<ReportSummary> summaries)
        {
            ArgumentNullException.ThrowIfNull(summaries);
            _Summaries = new List<ReportSummary>(summaries);
            _Reports.Bind(_Summaries);
        }

        /// <summary>
        /// Reload the saved subjects list from the profile store.
        /// </summary>
        public void RefreshSubjects()
        {
            _Subjects.SetItems(_Shell.Context.Profiles.List());
        }

        /// <inheritdoc />
        public void OnShown()
        {
            RefreshSubjects();
            string dir = _Shell.Context.ResultsDirectory;
            int max = MaxReports;
            Loading = Task.Run(async () =>
            {
                List<ReportSummary> list = await ReportLibrary.LoadAsync(dir, max, CancellationToken.None).ConfigureAwait(false);
                _Shell.Post(() => SetReports(list));
            });
        }

        /// <summary>
        /// The latest load of the results folder; completes once its result is posted to the UI loop.
        /// </summary>
        public Task Loading { get; private set; } = Task.CompletedTask;

        /// <inheritdoc />
        public bool OnBack()
        {
            return true;
        }

        private void NewEvaluation(SubjectSpec? prefill)
        {
            _Shell.Show(new NewEvaluationWizardScreen(_Shell, prefill));
        }

        private async Task OpenReportAsync()
        {
            string? path = await _Shell.PromptAsync("Open report: path to a report JSON file", "").ConfigureAwait(false);
            if (String.IsNullOrWhiteSpace(path)) return;
            EvaluationReport? report = await ReportLibrary.TryReadAsync(path.Trim(), CancellationToken.None).ConfigureAwait(false);
            _Shell.Post(() =>
            {
                if (report == null) _Shell.Notify("Not a Waffle report: " + path, NotificationSeverity.Error);
                else _Shell.Show(new ReportScreen(_Shell, report, path.Trim()));
            });
        }

        private async Task CompareAsync()
        {
            EvaluationReport? baseline = await PickReportAsync("Baseline report").ConfigureAwait(false);
            if (baseline == null) return;
            EvaluationReport? candidate = await PickReportAsync("Candidate report").ConfigureAwait(false);
            if (candidate == null) return;
            try
            {
                ComparisonReport comparison = await _Shell.Context.Evaluator.CompareAsync(baseline, candidate, new ComparisonOptions { AllowPartial = true }, CancellationToken.None).ConfigureAwait(false);
                _Shell.Post(() => _Shell.Show(new CompareScreen(_Shell, comparison)));
            }
            catch (WaffleException ex)
            {
                _Shell.Post(() => _Shell.Notify("Compare failed: " + ex.Message, NotificationSeverity.Error));
            }
        }

        private async Task<EvaluationReport?> PickReportAsync(string title)
        {
            List<ReportSummary> list = _Summaries.Where(s => s.Report != null).ToList();
            if (list.Count > 0)
            {
                List<string> options = list.Select(s => s.Describe()).ToList();
                options.Add("Enter a path...");
                int choice = await _Shell.SelectAsync(title, options.ToArray()).ConfigureAwait(false);
                if (choice < 0) return null;
                if (choice < list.Count) return list[choice].Report;
            }
            string? path = await _Shell.PromptAsync(title + ": path to a report JSON file", "").ConfigureAwait(false);
            if (String.IsNullOrWhiteSpace(path)) return null;
            EvaluationReport? report = await ReportLibrary.TryReadAsync(path.Trim(), CancellationToken.None).ConfigureAwait(false);
            if (report == null) _Shell.Post(() => _Shell.Notify("Not a Waffle report: " + path, NotificationSeverity.Error));
            return report;
        }
    }
}

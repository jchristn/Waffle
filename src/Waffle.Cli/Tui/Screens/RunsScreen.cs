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
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// Runs: every evaluation run of this session with its state, progress, trials, errors, failed checks, score so
    /// far and elapsed time. Enter opens the live view; x cancels, o opens the report, r reruns, u resumes, Delete removes a
    /// finished run. Refreshes when a run changes and once a second while runs are active and the screen is shown.
    /// </summary>
    public class RunsScreen : ITuiScreen, IScreenKeys
    {
        private readonly WaffleTuiShell _Shell;
        private readonly DataTable<RunHandle> _Table;
        private readonly KeyedWidget _Scope;
        private readonly LinesView _Summary = new LinesView();
        private readonly FramedStack _Root;
        private readonly object _TimerLock = new object();
        private Timer? _Timer = null;
        private bool _Subscribed = false;

        /// <inheritdoc />
        public string Title
        {
            get { return "Runs"; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The runs table.
        /// </summary>
        public DataTable<RunHandle> Table
        {
            get { return _Table; }
        }

        /// <summary>
        /// True while the one-second refresh timer is running.
        /// </summary>
        public bool TimerActive
        {
            get
            {
                lock (_TimerLock) return _Timer != null;
            }
        }

        /// <summary>
        /// Build the screen.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <exception cref="ArgumentNullException">Shell is null.</exception>
        public RunsScreen(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _Shell = shell;
            _Table = new DataTable<RunHandle>
            {
                EmptyText = "No runs yet.",
                StretchLastColumn = false
            };
            _Table.Column(new DataColumn<RunHandle>("#", r => r.Id.ToString(CultureInfo.InvariantCulture)) { Width = 4 })
                .Column(new DataColumn<RunHandle>("Model", r => r.Model) { MinWidth = 10 })
                .Column(new DataColumn<RunHandle>("State", r => r.Describe()) { Width = 16 })
                .Column(new DataColumn<RunHandle>("Progress", r => TuiText.Bar(r.Fraction, 5) + " " + ((int)Math.Round(r.Fraction * 100)).ToString(CultureInfo.InvariantCulture) + "%") { Width = 11 })
                .Column(new DataColumn<RunHandle>("Trials", r => Trials(r)) { Width = 9 })
                .Column(new DataColumn<RunHandle>("Errors", r => r.Progress == null ? "0" : r.Progress.Errors.ToString(CultureInfo.InvariantCulture)) { Width = 7 })
                .Column(new DataColumn<RunHandle>("Failures", r => r.FailureCount.ToString(CultureInfo.InvariantCulture)) { Width = 9 })
                .Column(new DataColumn<RunHandle>("Score", r => TuiText.Score(r.ScoreSoFar)) { Width = 6 })
                .Column(new DataColumn<RunHandle>("Elapsed", r => FormatElapsed(r.Elapsed(DateTime.UtcNow))) { Width = 8 });
            _Table.RowActivated += i => OpenLive();
            _Scope = new KeyedWidget(_Table)
                .On("x", "Cancel", () => _ = CancelSelectedAsync())
                .On("o", "Report", OpenReport)
                .On("r", "Rerun", Rerun)
                .On("u", "Resume", Resume)
                .On("delete", "Remove", RemoveSelected)
                .On("n", "New", () => _Shell.Navigate("new"));
            ButtonRow buttons = new ButtonRow();
            buttons.Add("Open", OpenLive);
            buttons.Add("Cancel", () => _ = CancelSelectedAsync());
            buttons.Add("Report", OpenReport);
            buttons.Add("Rerun", Rerun);
            buttons.Add("Resume", Resume);
            buttons.Add("Remove", RemoveSelected);
            buttons.Add("Clear finished", ClearFinished);
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(_Scope), StackSize.Weighted(1, 10), "Runs")
                .Add(Pad.Of(_Summary), StackSize.Fixed(2), null)
                .Add(Pad.Of(buttons), StackSize.Fixed(1), null);
            Refresh();
        }

        /// <inheritdoc />
        public void OnShown()
        {
            if (!_Subscribed)
            {
                _Shell.Runs.Changed += OnRunChanged;
                _Subscribed = true;
            }
            Refresh();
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
                new KeyValuePair<string, string>("Enter", "Open the live view of the selected run"),
                new KeyValuePair<string, string>("x", "Cancel the selected run (asks first when it is running)"),
                new KeyValuePair<string, string>("o", "Open the report of a finished run"),
                new KeyValuePair<string, string>("r", "Run the same settings again, with the same seed"),
                new KeyValuePair<string, string>("u", "Resume a canceled or incomplete run where it stopped"),
                new KeyValuePair<string, string>("Delete", "Remove a finished run from the list (its report stays)"),
                new KeyValuePair<string, string>("n", "New evaluation")
            };
        }

        /// <summary>
        /// Rebuild the table from the run manager. Call on the UI loop.
        /// </summary>
        public void Refresh()
        {
            RunHandle? selected = _Table.SelectedRow;
            List<RunHandle> runs = _Shell.Runs.Runs.ToList();
            _Table.Bind(runs);
            if (selected != null)
            {
                int index = runs.IndexOf(selected);
                if (index >= 0) _Table.Select(index);
            }
            int running = _Shell.Runs.RunningCount;
            int queued = _Shell.Runs.QueuedCount;
            if (runs.Count == 0)
            {
                _Summary.SetText(new[]
                {
                    "Start a run: press n for a new evaluation, or mark models in Models (g m).",
                    "Runs execute " + _Shell.Runs.Concurrency.ToString(CultureInfo.InvariantCulture) + " at a time; leaving a live view never stops its run."
                });
            }
            else
            {
                int done = runs.Count(r => !r.IsActive);
                _Summary.SetText(new[]
                {
                    runs.Count.ToString(CultureInfo.InvariantCulture) + " runs: " + running.ToString(CultureInfo.InvariantCulture) + " running, "
                        + queued.ToString(CultureInfo.InvariantCulture) + " queued, " + done.ToString(CultureInfo.InvariantCulture) + " finished. "
                        + "Concurrency " + _Shell.Runs.Concurrency.ToString(CultureInfo.InvariantCulture) + " (Settings).",
                    "Enter live view  x cancel  o report  r rerun  u resume  Del remove"
                });
            }
            UpdateTimer(running + queued > 0);
            _Shell.App.RequestRender();
        }

        private bool IsCurrent
        {
            get { return ReferenceEquals(_Shell.Current, this); }
        }

        private void OnRunChanged(RunHandle run)
        {
            if (!IsCurrent)
            {
                Detach();
                return;
            }
            Refresh();
        }

        private void Detach()
        {
            if (_Subscribed)
            {
                _Shell.Runs.Changed -= OnRunChanged;
                _Subscribed = false;
            }
            UpdateTimer(false);
        }

        private void UpdateTimer(bool want)
        {
            lock (_TimerLock)
            {
                if (want && _Timer == null && IsCurrent)
                {
                    _Timer = new Timer(_ => _Shell.Post(Tick), null, 1000, 1000);
                }
                else if (!want && _Timer != null)
                {
                    _Timer.Dispose();
                    _Timer = null;
                }
            }
        }

        private void Tick()
        {
            if (!IsCurrent)
            {
                Detach();
                return;
            }
            Refresh();
        }

        private void OpenLive()
        {
            RunHandle? run = _Table.SelectedRow;
            if (run == null) return;
            _Shell.Show(new LiveRunScreen(_Shell, run));
        }

        private async Task CancelSelectedAsync()
        {
            RunHandle? run = _Table.SelectedRow;
            if (run == null || !run.IsActive) return;
            if (run.State == RunStateEnum.Running)
            {
                bool ok = await _Shell.ConfirmAsync("Cancel run " + run.Id.ToString(CultureInfo.InvariantCulture) + " (" + run.Model + ")? The partial report is still written.", "Cancel run", "Keep running").ConfigureAwait(false);
                if (!ok) return;
            }
            _Shell.Post(() =>
            {
                _Shell.Runs.Cancel(run);
                Refresh();
            });
        }

        private void OpenReport()
        {
            RunHandle? run = _Table.SelectedRow;
            if (run == null) return;
            if (run.Report == null)
            {
                _Shell.Notify(run.IsActive ? "The run has not finished yet." : "This run has no report" + (run.Error != null ? ": " + run.Error : "."), NotificationSeverity.Info);
                return;
            }
            _Shell.OpenRunReport(run);
        }

        private void Rerun()
        {
            RunHandle? run = _Table.SelectedRow;
            if (run == null) return;
            RunHandle again = _Shell.Runs.Rerun(run);
            _Shell.Notify("Queued run " + again.Id.ToString(CultureInfo.InvariantCulture) + " for " + again.Model + ".", NotificationSeverity.Info);
            Refresh();
        }

        private void Resume()
        {
            RunHandle? run = _Table.SelectedRow;
            if (run == null) return;
            RunHandle? next = _Shell.Runs.Resume(run);
            if (next == null)
            {
                _Shell.Notify(run.IsActive ? "The run has not stopped yet." : "There is nothing to resume: the run is complete, was already resumed, or stopped before it began.", NotificationSeverity.Info);
                return;
            }
            _Shell.Notify("Run " + next.Id.ToString(CultureInfo.InvariantCulture) + " continues run " + run.Id.ToString(CultureInfo.InvariantCulture) + " for " + next.Model + ".", NotificationSeverity.Info);
            Refresh();
        }

        private void RemoveSelected()
        {
            RunHandle? run = _Table.SelectedRow;
            if (run == null) return;
            if (!_Shell.Runs.Remove(run))
            {
                _Shell.Notify("Cancel the run before removing it.", NotificationSeverity.Warning);
                return;
            }
            Refresh();
        }

        private void ClearFinished()
        {
            _Shell.Runs.ClearFinished();
            Refresh();
        }

        private static string Trials(RunHandle run)
        {
            if (run.Progress == null) return "-";
            return run.Progress.CompletedTrials.ToString(CultureInfo.InvariantCulture) + "/" + run.Progress.TotalTrials.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Format a duration as m:ss or h:mm:ss.
        /// </summary>
        /// <param name="elapsed">Duration.</param>
        /// <returns>Text.</returns>
        public static string FormatElapsed(TimeSpan elapsed)
        {
            if (elapsed <= TimeSpan.Zero) return "-";
            if (elapsed.TotalHours >= 1) return ((int)elapsed.TotalHours).ToString(CultureInfo.InvariantCulture) + ":" + elapsed.Minutes.ToString("00", CultureInfo.InvariantCulture) + ":" + elapsed.Seconds.ToString("00", CultureInfo.InvariantCulture);
            return elapsed.Minutes.ToString(CultureInfo.InvariantCulture) + ":" + elapsed.Seconds.ToString("00", CultureInfo.InvariantCulture);
        }
    }
}

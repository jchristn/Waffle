namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// Live view of one run: a progress bar per dimension (MultiProgress), live compliance per dimension, the failed
    /// checks as they happen and usage so far. The screen only watches a RunHandle owned by the RunManager: Esc goes
    /// back and the run continues; x cancels after a confirmation. When the run ends, Enter opens its report.
    /// </summary>
    public class LiveRunScreen : ITuiScreen, IScreenKeys
    {
        private readonly WaffleTuiShell _Shell;
        private readonly RunHandle _Run;
        private readonly FramedStack _Root;
        private readonly MultiProgress _Progress = new MultiProgress();
        private readonly Dictionary<string, ProgressTask> _Tasks = new Dictionary<string, ProgressTask>(StringComparer.Ordinal);
        private readonly Table _Compliance;
        private readonly ActivityTimeline _Timeline = new ActivityTimeline { Spacing = 0 };
        private readonly KeyedWidget _Scope;
        private readonly LinesView _Usage = new LinesView();
        private int _FailuresShown = 0;
        private bool _Subscribed = false;
        private int _MaxTimelineEntries = 200;

        /// <summary>
        /// Most failed checks kept on the timeline. Default 200.
        /// Minimum 1, maximum 100000.
        /// </summary>
        public int MaxTimelineEntries
        {
            get { return _MaxTimelineEntries; }
            set { _MaxTimelineEntries = CliGuard.Range(value, 1, 100000); }
        }

        /// <inheritdoc />
        public string Title
        {
            get { return "Run " + _Run.Id.ToString(CultureInfo.InvariantCulture) + ": " + _Run.Model; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// The run this screen shows.
        /// </summary>
        public RunHandle Run
        {
            get { return _Run; }
        }

        /// <summary>
        /// Failed checks shown so far (including those dropped from the timeline).
        /// </summary>
        public int FailureCount
        {
            get { return _FailuresShown; }
        }

        /// <summary>
        /// Attach to a run. The screen never starts or owns the run.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="run">Run. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public LiveRunScreen(WaffleTuiShell shell, RunHandle run)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(run);
            _Shell = shell;
            _Run = run;
            _Compliance = new Table(new[] { "Dimension", "Trials", "Live compliance", "Errors" }) { Sizing = ColumnSizing.FitContent };
            _Scope = new KeyedWidget(new ScrollView(_Timeline, 200, 400))
                .On("x", "Cancel run", Cancel)
                .On("enter", "Open report", OpenReport)
                .On("o", "Open report", OpenReport, false);

            FramedStack top = new FramedStack(SplitOrientation.Horizontal)
                .Add(Pad.Of(_Progress), StackSize.Weighted(1, 20), "Progress")
                .Add(Pad.Of(_Compliance), StackSize.Weighted(1, 30), "Compliance so far");
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(Pad.Of(top), StackSize.Weighted(1, 6))
                .Add(Pad.Of(_Scope), StackSize.Weighted(1, 4), "Failed checks")
                .Add(Pad.Of(_Usage), StackSize.Fixed(2), "Status (Esc back, x cancels)");
            Refresh();
        }

        /// <summary>
        /// Update every pane from the run. Call on the UI loop.
        /// </summary>
        public void Refresh()
        {
            if (_Run.Progress != null) ApplyProgress(_Run.Progress);
            AppendNewFailures();
            _Usage.SetText(StatusLines());
            _Shell.App.RequestRender();
        }

        /// <summary>
        /// The timeline entries as plain text, oldest first.
        /// </summary>
        /// <returns>Entry texts.</returns>
        public List<string> TimelineTexts()
        {
            return _Timeline.Entries.Select(e => e.Text).ToList();
        }

        /// <summary>
        /// Ask to cancel the run (queued runs cancel at once).
        /// </summary>
        public void Cancel()
        {
            if (!_Run.IsActive) return;
            if (_Run.State == RunStateEnum.Queued)
            {
                _Shell.Runs.Cancel(_Run);
                return;
            }
            _ = _Shell.ConfirmAsync("Cancel run " + _Run.Id.ToString(CultureInfo.InvariantCulture) + " (" + _Run.Model + ")? The partial report is still written.", "Cancel run", "Keep running").ContinueWith(t =>
            {
                if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && t.Result) _Shell.Post(() => _Shell.Runs.Cancel(_Run));
            }, System.Threading.Tasks.TaskScheduler.Default);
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
            Detach();
            return false;
        }

        /// <inheritdoc />
        public List<KeyValuePair<string, string>> ScreenKeys()
        {
            return new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("Esc", "Back; the run keeps going"),
                new KeyValuePair<string, string>("x", "Cancel the run (asks first)"),
                new KeyValuePair<string, string>("Enter, o", "Open the report once the run has finished")
            };
        }

        private void OnRunChanged(RunHandle run)
        {
            if (!ReferenceEquals(_Shell.Current, this))
            {
                Detach();
                return;
            }
            if (ReferenceEquals(run, _Run)) Refresh();
        }

        private void Detach()
        {
            if (!_Subscribed) return;
            _Shell.Runs.Changed -= OnRunChanged;
            _Subscribed = false;
        }

        private void OpenReport()
        {
            if (_Run.Report == null) return;
            Detach();
            _Shell.OpenRunReport(_Run);
        }

        private void ApplyProgress(EvaluationProgress progress)
        {
            _Compliance.ClearRows();
            foreach (DimensionProgress d in progress.Dimensions)
            {
                ProgressTask? task;
                if (!_Tasks.TryGetValue(d.Dimension, out task))
                {
                    task = _Progress.Add(d.Dimension, 0);
                    _Tasks[d.Dimension] = task;
                }
                double fraction = d.TotalTrials > 0 ? (double)d.CompletedTrials / d.TotalTrials : 0;
                task.Report(Math.Max(0, Math.Min(1, fraction)));
                double? live = d.Score ?? (d.GradedTrials > 0 ? d.ScoreSum / d.GradedTrials : (double?)null);
                _Compliance.AddRow(new[]
                {
                    d.Dimension,
                    d.CompletedTrials.ToString(CultureInfo.InvariantCulture) + "/" + d.TotalTrials.ToString(CultureInfo.InvariantCulture),
                    TuiText.Bar(live, 10) + " " + TuiText.Score(live),
                    d.Errors.ToString(CultureInfo.InvariantCulture)
                });
            }
        }

        private void AppendNewFailures()
        {
            int fresh = _Run.FailureCount - _FailuresShown;
            if (fresh <= 0) return;
            IReadOnlyList<RunFailure> kept = _Run.Failures;
            int take = Math.Min(fresh, kept.Count);
            for (int i = kept.Count - take; i < kept.Count; i++) Append(kept[i]);
            _FailuresShown = _Run.FailureCount;
        }

        private void Append(RunFailure failure)
        {
            if (_Timeline.Entries.Count >= MaxTimelineEntries)
            {
                List<ActivityEntry> keep = _Timeline.Entries.Skip(_Timeline.Entries.Count - MaxTimelineEntries + 1).ToList();
                List<string> texts = keep.Select(e => e.Text).ToList();
                List<string?> details = keep.Select(e => e.Detail).ToList();
                List<ActivityStatus> states = keep.Select(e => e.Status).ToList();
                _Timeline.Clear();
                for (int i = 0; i < texts.Count; i++) _Timeline.Add(texts[i], states[i], details[i]);
            }
            _Timeline.Add(failure.Text, ActivityStatus.Failed, failure.Detail);
        }

        private List<string> StatusLines()
        {
            EvaluationProgress? p = _Run.Progress;
            string elapsed = RunsScreen.FormatElapsed(_Run.Elapsed(DateTime.UtcNow));
            string trials = p == null
                ? "no trials yet"
                : p.CompletedTrials.ToString(CultureInfo.InvariantCulture) + " of " + p.TotalTrials.ToString(CultureInfo.InvariantCulture) + " trials";
            string detail = (p == null ? "0" : p.Errors.ToString(CultureInfo.InvariantCulture)) + " errors, "
                + _Run.FailureCount.ToString(CultureInfo.InvariantCulture) + " failed checks"
                + (p == null ? "" : ". Tokens: " + TuiText.Count(p.InputTokens) + " in, " + TuiText.Count(p.OutputTokens) + " out")
                + (p == null || p.EstimatedCostUsd == null ? "" : ", about $" + p.EstimatedCostUsd.Value.ToString("0.00", CultureInfo.InvariantCulture));
            switch (_Run.State)
            {
                case RunStateEnum.Queued:
                    return new List<string> { "Queued: waiting for a free slot (" + _Shell.Runs.RunningCount.ToString(CultureInfo.InvariantCulture) + " running).", "x cancels." };
                case RunStateEnum.Running:
                    return new List<string> { (p == null ? "Starting" : p.Phase.ToString()) + ": " + trials + ", " + elapsed, detail };
                case RunStateEnum.Completed:
                    return new List<string> { "Finished: Enter opens the report. " + _Run.Describe() + ", " + trials + ", " + elapsed, detail };
                case RunStateEnum.Canceled:
                    return new List<string> { "Canceled" + (_Run.Report != null ? ": Enter opens the partial report." : ".") + " " + trials, detail };
                default:
                    return new List<string> { "Failed: " + (_Run.Error ?? "unknown error"), detail };
            }
        }
    }
}

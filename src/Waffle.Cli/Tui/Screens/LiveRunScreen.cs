namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit;
    using TUIKit.Layout;
    using TUIKit.Modals;
    using TUIKit.Widgets;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Live run: a progress bar per dimension (MultiProgress), live compliance per dimension, an activity timeline of
    /// failed checks as they happen, usage and cost so far. Esc asks to cancel; a canceled run still writes its partial
    /// report. When the run ends the reports are written to the results folder and the Report screen opens.
    /// </summary>
    public class LiveRunScreen : ITuiScreen
    {
        private readonly WaffleTuiShell _Shell;
        private readonly EvaluationDraft _Draft;
        private readonly FramedStack _Root;
        private readonly MultiProgress _Progress = new MultiProgress();
        private readonly Dictionary<string, ProgressTask> _Tasks = new Dictionary<string, ProgressTask>(StringComparer.Ordinal);
        private readonly Table _Compliance;
        private readonly ActivityTimeline _Timeline = new ActivityTimeline { Spacing = 0 };
        private readonly LinesView _Usage = new LinesView();
        private readonly CancellationTokenSource _Cts = new CancellationTokenSource();
        private int _FailureCount = 0;
        private bool _Running = false;

        /// <summary>
        /// Most failed checks kept on the timeline. Default 200.
        /// </summary>
        public int MaxTimelineEntries { get; set; } = 200;

        /// <inheritdoc />
        public string Title
        {
            get { return "Live run: " + _Draft.Model; }
        }

        /// <inheritdoc />
        public IWidget Root
        {
            get { return _Root; }
        }

        /// <summary>
        /// True while the run is in progress.
        /// </summary>
        public bool Running
        {
            get { return _Running; }
        }

        /// <summary>
        /// Failed checks seen so far.
        /// </summary>
        public int FailureCount
        {
            get { return _FailureCount; }
        }

        /// <summary>
        /// Path of the JSON report written at the end, or null.
        /// </summary>
        public string? ReportPath { get; private set; } = null;

        /// <summary>
        /// Build the screen. Call Start to begin the run.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="draft">Wizard answers. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public LiveRunScreen(WaffleTuiShell shell, EvaluationDraft draft)
        {
            ArgumentNullException.ThrowIfNull(shell);
            ArgumentNullException.ThrowIfNull(draft);
            _Shell = shell;
            _Draft = draft;
            _Compliance = new Table(new[] { "Dimension", "Trials", "Live compliance", "Errors" }) { Sizing = ColumnSizing.FitContent };
            _Usage.SetText(new[] { "Starting..." });

            FramedStack top = new FramedStack(SplitOrientation.Horizontal)
                .Add(_Progress, StackSize.Weighted(1, 20), "Progress")
                .Add(_Compliance, StackSize.Weighted(1, 30), "Compliance so far");
            _Root = new FramedStack(SplitOrientation.Vertical)
                .Add(top, StackSize.Weighted(1, 6))
                .Add(new ScrollView(_Timeline, 200, 400), StackSize.Weighted(1, 4), "Failed checks")
                .Add(_Usage, StackSize.Fixed(2), "Usage (Esc cancels)");
        }

        /// <summary>
        /// Start the run in the background.
        /// </summary>
        public void Start()
        {
            if (_Running) return;
            _Running = true;
            _ = Task.Run(() => RunAsync(_Cts.Token));
        }

        /// <summary>
        /// Show a progress snapshot. Call on the UI loop.
        /// </summary>
        /// <param name="progress">Snapshot. Not null.</param>
        /// <exception cref="ArgumentNullException">Progress is null.</exception>
        public void ApplyProgress(EvaluationProgress progress)
        {
            ArgumentNullException.ThrowIfNull(progress);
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
            List<string> lines = new List<string>
            {
                progress.Phase.ToString() + ": " + progress.CompletedTrials.ToString(CultureInfo.InvariantCulture) + " of " + progress.TotalTrials.ToString(CultureInfo.InvariantCulture)
                    + " trials, " + progress.Errors.ToString(CultureInfo.InvariantCulture) + " errors, " + _FailureCount.ToString(CultureInfo.InvariantCulture) + " failed checks",
                "Tokens: " + TuiText.Count(progress.InputTokens) + " in, " + TuiText.Count(progress.OutputTokens) + " out"
                    + (progress.EstimatedCostUsd == null ? "" : ", about $" + progress.EstimatedCostUsd.Value.ToString("0.00", CultureInfo.InvariantCulture))
            };
            _Usage.SetText(lines);
        }

        /// <summary>
        /// Add the failed checks of a graded or errored trial to the timeline. Call on the UI loop.
        /// </summary>
        /// <param name="trial">Trial event. Not null.</param>
        /// <exception cref="ArgumentNullException">Trial is null.</exception>
        public void AddFailures(TrialEvent trial)
        {
            ArgumentNullException.ThrowIfNull(trial);
            if (trial.Result == null) return;
            if (trial.Result.Status == TrialStatusEnum.Error)
            {
                Append(trial.CaseId + " trial " + trial.Trial.ToString(CultureInfo.InvariantCulture) + ": error", TuiText.Truncate(TuiText.Plain(trial.Result.Error ?? trial.Message), 120));
                return;
            }
            foreach (CheckResult check in trial.Result.Checks.Where(c => c.Required && c.Status == CheckStatusEnum.Failed))
                Append(trial.CaseId + " trial " + trial.Trial.ToString(CultureInfo.InvariantCulture) + ": " + check.Id, TuiText.Truncate(TuiText.Plain(check.Evidence), 120));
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
        /// Request cancellation of the run.
        /// </summary>
        public void Cancel()
        {
            _Cts.Cancel();
        }

        /// <inheritdoc />
        public void OnShown()
        {
        }

        /// <inheritdoc />
        public bool OnBack()
        {
            if (!_Running) return false;
            _ = _Shell.ConfirmAsync("Cancel the run? The partial report is still written.", "Cancel run", "Keep running").ContinueWith(t =>
            {
                if (t.Status == TaskStatus.RanToCompletion && t.Result) Cancel();
            }, TaskScheduler.Default);
            return true;
        }

        private void Append(string text, string detail)
        {
            _FailureCount++;
            if (_Timeline.Entries.Count >= MaxTimelineEntries)
            {
                List<ActivityEntry> keep = _Timeline.Entries.Skip(_Timeline.Entries.Count - MaxTimelineEntries + 1).ToList();
                List<string> texts = keep.Select(e => e.Text).ToList();
                List<string?> details = keep.Select(e => e.Detail).ToList();
                _Timeline.Clear();
                for (int i = 0; i < texts.Count; i++) _Timeline.Add(texts[i], ActivityStatus.Failed, details[i]);
            }
            _Timeline.Add(text, ActivityStatus.Failed, detail);
        }

        private async Task RunAsync(CancellationToken token)
        {
            ISubject? subject = null;
            ISubject? judgeSubject = null;
            try
            {
                SubjectBuildResult built = _Shell.Context.BuildSubject(_Draft.ToSubjectSpec());
                subject = built.Subject ?? throw new WaffleConfigurationException("The subject could not be built.");
                EvaluationRequest request = _Draft.ToRequest();
                request.Subject = subject;
                request.SecretValues.AddRange(built.SecretValues);
                SubjectSpec? judgeSpec = _Draft.ToJudgeSpec();
                if (judgeSpec != null)
                {
                    SubjectBuildResult judgeBuilt = _Shell.Context.BuildSubject(judgeSpec);
                    judgeSubject = judgeBuilt.Subject;
                    if (judgeSubject != null)
                    {
                        request.SecretValues.AddRange(judgeBuilt.SecretValues);
                        request.Judge = new SubjectJudge(judgeSubject, new JudgeOptions { SubjectModel = _Draft.Model });
                    }
                }

                WaffleEvaluator evaluator = _Shell.Context.Evaluator;
                evaluator.Events.TrialGraded = e => _Shell.Post(() => AddFailures(e));
                evaluator.Events.Error = e => _Shell.Post(() => AddFailures(e));
                Progress<EvaluationProgress> progress = new Progress<EvaluationProgress>(p => _Shell.Post(() => ApplyProgress(p)));
                EvaluationReport report = await evaluator.RunAsync(request, progress, token).ConfigureAwait(false);
                string path = await WriteReportsAsync(report).ConfigureAwait(false);
                _Shell.Post(() =>
                {
                    _Running = false;
                    ReportPath = path;
                    _Shell.Notify(report.Complete ? "Run complete. Report written to " + path : "Run incomplete: " + (report.IncompleteReason ?? "") + ". Report written to " + path,
                        report.Complete ? NotificationSeverity.Success : NotificationSeverity.Warning);
                    _Shell.Replace(new ReportScreen(_Shell, report, path));
                });
            }
            catch (WaffleException ex)
            {
                Fail("Run failed: " + ex.Message);
            }
            catch (IOException ex)
            {
                Fail("Could not write the report: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Fail("Could not write the report: " + ex.Message);
            }
            catch (OperationCanceledException)
            {
                Fail("Run canceled.");
            }
            finally
            {
                judgeSubject?.Dispose();
                subject?.Dispose();
            }
        }

        private void Fail(string message)
        {
            _Shell.Post(() =>
            {
                _Running = false;
                _Usage.SetText(new[] { message, "Press Esc to go back." });
                _Shell.Notify(message, NotificationSeverity.Error);
            });
        }

        private async Task<string> WriteReportsAsync(EvaluationReport report)
        {
            string dir = _Shell.Context.ResultsDirectory;
            Directory.CreateDirectory(dir);
            string baseName = ReportFileNames.BaseName(report.StartedUtc, report.Subject.Model, report.Settings.Label);
            string json = Path.Combine(dir, baseName + ".json");
            string md = Path.Combine(dir, baseName + ".md");
            await JsonReportWriter.WriteFileAsync(report, json, CancellationToken.None).ConfigureAwait(false);
            await File.WriteAllTextAsync(md, MarkdownReportWriter.Render(report), new UTF8Encoding(false), CancellationToken.None).ConfigureAwait(false);
            return json;
        }
    }
}

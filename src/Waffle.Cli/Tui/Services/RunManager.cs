namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// The TUI's queue of evaluation runs. Runs keep going while the user browses other screens. At most
    /// Concurrency runs execute at once; the rest wait in order. Every state change is applied on the UI thread through
    /// the poster given to the constructor, then Changed is raised there.
    /// </summary>
    public class RunManager
    {
        private readonly List<RunHandle> _Runs = new List<RunHandle>();
        private readonly Action<Action> _Post;
        private readonly Func<SubjectSpec, SubjectBuildResult> _BuildSubject;
        private readonly Func<WaffleEvaluator> _NewEvaluator;
        private readonly Func<string> _ResultsDirectory;
        private readonly CliEnvironment? _Env;
        private readonly System.Collections.Concurrent.ConcurrentDictionary<int, Task> _Tasks = new System.Collections.Concurrent.ConcurrentDictionary<int, Task>();
        private int _NextId = 1;
        private int _Concurrency = 1;

        /// <summary>
        /// Raised on the UI thread after any run changes state or progress. The argument is the run.
        /// </summary>
        public event Action<RunHandle>? Changed;

        /// <summary>
        /// Raised on the UI thread when a run ends (completed, failed or canceled).
        /// </summary>
        public event Action<RunHandle>? Finished;

        /// <summary>
        /// Runs executed at once, 1 to 8. Default 1: local model servers serve one request stream best.
        /// </summary>
        public int Concurrency
        {
            get { return _Concurrency; }
            set { _Concurrency = Math.Max(1, Math.Min(8, value)); }
        }

        /// <summary>
        /// Every run of this session, oldest first.
        /// </summary>
        public IReadOnlyList<RunHandle> Runs
        {
            get { return _Runs; }
        }

        /// <summary>
        /// Runs running now.
        /// </summary>
        public int RunningCount
        {
            get { return _Runs.Count(r => r.State == RunStateEnum.Running); }
        }

        /// <summary>
        /// Runs waiting for a slot.
        /// </summary>
        public int QueuedCount
        {
            get { return _Runs.Count(r => r.State == RunStateEnum.Queued); }
        }

        /// <summary>
        /// Create a run manager.
        /// </summary>
        /// <param name="post">Runs an action on the UI thread.</param>
        /// <param name="buildSubject">Builds a subject from a spec.</param>
        /// <param name="newEvaluator">Creates an evaluator for one run (each run needs its own event hooks).</param>
        /// <param name="resultsDirectory">Folder reports are written to.</param>
        /// <param name="env">Environment for journals and the judges a run profile names, or null to keep no journals.</param>
        public RunManager(Action<Action> post, Func<SubjectSpec, SubjectBuildResult> buildSubject, Func<WaffleEvaluator> newEvaluator, Func<string> resultsDirectory, CliEnvironment? env = null)
        {
            ArgumentNullException.ThrowIfNull(post);
            ArgumentNullException.ThrowIfNull(buildSubject);
            ArgumentNullException.ThrowIfNull(newEvaluator);
            ArgumentNullException.ThrowIfNull(resultsDirectory);
            _Post = post;
            _BuildSubject = buildSubject;
            _NewEvaluator = newEvaluator;
            _ResultsDirectory = resultsDirectory;
            _Env = env;
        }

        /// <summary>
        /// Queue a run. Call on the UI thread. It starts at once when a slot is free.
        /// </summary>
        /// <param name="draft">Settings; the run keeps its own copy.</param>
        /// <returns>The run.</returns>
        public RunHandle Enqueue(EvaluationDraft draft)
        {
            ArgumentNullException.ThrowIfNull(draft);
            RunHandle run = new RunHandle(_NextId++, draft);
            _Runs.Add(run);
            Raise(run);
            Pump();
            return run;
        }

        /// <summary>
        /// Queue one run per draft, giving every run the same seed (the first draft's, or a new one) so their reports
        /// compare. Call on the UI thread.
        /// </summary>
        /// <param name="drafts">Settings, one per model.</param>
        /// <returns>The runs, in order.</returns>
        public List<RunHandle> EnqueueBatch(IEnumerable<EvaluationDraft> drafts)
        {
            ArgumentNullException.ThrowIfNull(drafts);
            List<EvaluationDraft> list = drafts.ToList();
            int seed = list.Select(d => d.Seed).FirstOrDefault(s => s != null) ?? NewSeed();
            List<RunHandle> runs = new List<RunHandle>();
            foreach (EvaluationDraft d in list)
            {
                EvaluationDraft copy = d.Clone();
                copy.Seed = seed;
                runs.Add(Enqueue(copy));
            }
            return runs;
        }

        /// <summary>
        /// Find a run by id.
        /// </summary>
        /// <param name="id">Id. Any value is valid.</param>
        /// <returns>The run or null.</returns>
        public RunHandle? Find(int id)
        {
            return _Runs.FirstOrDefault(r => r.Id == id);
        }

        /// <summary>
        /// Cancel a run. A queued run is canceled at once; a running run stops after its current requests and still
        /// writes its partial report. Call on the UI thread.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>True when the run was active.</returns>
        public bool Cancel(RunHandle run)
        {
            ArgumentNullException.ThrowIfNull(run);
            if (run.State == RunStateEnum.Queued)
            {
                run.State = RunStateEnum.Canceled;
                run.FinishedUtc = DateTime.UtcNow;
                Raise(run);
                RaiseFinished(run);
                return true;
            }
            if (run.State == RunStateEnum.Running)
            {
                run.Cancellation.Cancel();
                return true;
            }
            return false;
        }

        /// <summary>
        /// Cancel every active run.
        /// </summary>
        public void CancelAll()
        {
            foreach (RunHandle run in _Runs.Where(r => r.IsActive).ToList()) Cancel(run);
        }

        /// <summary>
        /// Remove a finished run from the list. Its report files stay. Call on the UI thread.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>True when removed; false for an active run.</returns>
        public bool Remove(RunHandle run)
        {
            ArgumentNullException.ThrowIfNull(run);
            if (run.IsActive) return false;
            bool removed = _Runs.Remove(run);
            if (removed) Raise(run);
            return removed;
        }

        /// <summary>
        /// Remove every finished run.
        /// </summary>
        /// <returns>How many were removed.</returns>
        public int ClearFinished()
        {
            List<RunHandle> done = _Runs.Where(r => !r.IsActive).ToList();
            foreach (RunHandle r in done) _Runs.Remove(r);
            if (done.Count > 0) Raise(done[0]);
            return done.Count;
        }

        /// <summary>
        /// Queue the same settings again, with the same seed.
        /// </summary>
        /// <param name="run">Run to repeat.</param>
        /// <returns>The new run.</returns>
        public RunHandle Rerun(RunHandle run)
        {
            ArgumentNullException.ThrowIfNull(run);
            EvaluationDraft d = run.Draft.Clone();
            if (d.Seed == null && run.Report != null) d.Seed = run.Report.Settings.Seed;
            return Enqueue(d);
        }

        /// <summary>
        /// Continue a canceled, failed or incomplete run from its journal, as a new run in the list. Call on the UI thread.
        /// </summary>
        /// <param name="run">Run to continue.</param>
        /// <returns>The new run, or null when the run is active or has no journal.</returns>
        public RunHandle? Resume(RunHandle run)
        {
            ArgumentNullException.ThrowIfNull(run);
            if (run.IsActive || run.JournalPath == null || !File.Exists(run.JournalPath)) return null;
            RunHandle next = new RunHandle(_NextId++, run.Draft, run.JournalPath);
            run.JournalPath = null;
            _Runs.Add(next);
            Raise(next);
            Pump();
            return next;
        }

        /// <summary>
        /// Wait until no run works any more, also when the UI thread has ended. Their reports are then written. Any thread.
        /// </summary>
        /// <param name="limit">Longest wait. Not negative.</param>
        /// <returns>True when all ended in time.</returns>
        /// <exception cref="ArgumentOutOfRangeException">limit is negative.</exception>
        public async Task<bool> WaitAsync(TimeSpan limit)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(limit, TimeSpan.Zero);
            Task all = Task.WhenAll(_Tasks.Values.ToArray());
            return await Task.WhenAny(all, Task.Delay(limit)).ConfigureAwait(false) == all;
        }

        /// <summary>
        /// Start queued runs while slots are free. Call on the UI thread.
        /// </summary>
        public void Pump()
        {
            while (RunningCount < Concurrency)
            {
                RunHandle? next = _Runs.FirstOrDefault(r => r.State == RunStateEnum.Queued);
                if (next == null) return;
                next.State = RunStateEnum.Running;
                next.StartedUtc = DateTime.UtcNow;
                Raise(next);
                RunHandle captured = next;
                _Tasks[captured.Id] = Task.Run(() => ExecuteAsync(captured));
            }
        }

        private static int NewSeed()
        {
            return (int)(DateTime.UtcNow.Ticks % 1000000);
        }

        private async Task ExecuteAsync(RunHandle run)
        {
            ISubject? subject = null;
            ISubject? judgeSubject = null;
            FileRunJournal? journal = null;
            List<SubjectJudge> named = new List<SubjectJudge>();
            CancellationToken token = run.Cancellation.Token;
            Action? end = null;
            try
            {
                string? problem = OutputTargets.Problem(_ResultsDirectory(), true);
                if (problem != null) throw new WaffleConfigurationException("The results folder " + _ResultsDirectory() + " cannot be written: " + problem + " Choose another one in Settings.");
                SubjectBuildResult built = _BuildSubject(run.Draft.ToSubjectSpec());
                subject = built.Subject ?? throw new WaffleConfigurationException("The subject could not be built.");
                EvaluationRequest request = run.Draft.ToRequest();
                request.Subject = subject;
                request.SecretValues.AddRange(built.SecretValues);
                SubjectSpec? judgeSpec = run.Draft.ToJudgeSpec();
                if (judgeSpec != null)
                {
                    SubjectBuildResult judgeBuilt = _BuildSubject(judgeSpec);
                    judgeSubject = judgeBuilt.Subject;
                    if (judgeSubject != null)
                    {
                        request.SecretValues.AddRange(judgeBuilt.SecretValues);
                        request.Judge = new SubjectJudge(judgeSubject, new JudgeOptions { SubjectModel = run.Draft.Model });
                    }
                }

                foreach (string name in _Env == null ? new List<string>() : RunProfileFiles.JudgeNames(run.Draft.Profile))
                {
                    SubjectJudge? judge = SubjectResolver.BuildNamedJudge(_Env!, name, run.Draft.Model, request.SecretValues);
                    if (judge == null) continue;
                    named.Add(judge);
                    request.Judges[name] = judge;
                }
                journal = OpenJournal(run, request.SecretValues);
                if (run.ResumeFrom == null) request.Journal = journal;

                ProfileSteps.PrepareForTui(request);
                WaffleEvaluator evaluator = _NewEvaluator();
                evaluator.Events.TrialGraded = e => _Post(() => AddFailures(run, e));
                evaluator.Events.Error = e => _Post(() => AddFailures(run, e));
                Progress<EvaluationProgress> progress = new Progress<EvaluationProgress>(p => _Post(() =>
                {
                    run.Progress = p;
                    Raise(run);
                }));
                EvaluationReport report = run.ResumeFrom != null && journal != null ? await evaluator.ResumeAsync(request, journal, progress, token).ConfigureAwait(false)
                    : await evaluator.RunAsync(request, progress, token).ConfigureAwait(false);
                string path = await WriteReportsAsync(report).ConfigureAwait(false);
                run.Written = path;
                string? damage = journal == null ? null : JournalFiles.DamageWarning(journal);
                if (damage != null) _Post(() => run.AddFailure(new RunFailure { Text = "Journal", Detail = damage }));
                if (journal != null && report.Complete && !ProfileSteps.Interrupted(request, report, token))
                {
                    journal.Delete();
                }
                end = () => End(run, token.IsCancellationRequested ? RunStateEnum.Canceled : RunStateEnum.Completed, report, path, null);
            }
            catch (OperationCanceledException)
            {
                end = () => End(run, RunStateEnum.Canceled, null, null, null);
            }
            catch (WaffleException ex)
            {
                end = () => End(run, RunStateEnum.Failed, null, null, ex.Message);
            }
            catch (CliUsageException ex)
            {
                end = () => End(run, RunStateEnum.Failed, null, null, ex.Message);
            }
            catch (IOException ex)
            {
                end = () => End(run, RunStateEnum.Failed, null, null, "Could not write the report: " + ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                end = () => End(run, RunStateEnum.Failed, null, null, "Could not write the report: " + ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                end = () => End(run, RunStateEnum.Failed, null, null, ex.Message);
            }
            finally
            {
                journal?.Dispose();
                foreach (SubjectJudge judge in named) judge.Dispose();
                judgeSubject?.Dispose();
                subject?.Dispose();
            }
            // Only now is the journal free, so that the run can be resumed as soon as it shows as ended.
            if (end != null) _Post(end);
        }

        // A run without a journal still runs; it just cannot be resumed.
        private FileRunJournal? OpenJournal(RunHandle run, List<string> secrets)
        {
            if (run.ResumeFrom != null)
            {
                run.Journal = run.ResumeFrom;
                _Post(() => run.JournalPath = run.ResumeFrom);
                return JournalFiles.Create(run.ResumeFrom);
            }
            if (_Env == null) return null;
            try
            {
                FileRunJournal journal = JournalFiles.Create(JournalFiles.NewPath(_Env, run.Model, run.Draft.Label));
                JournalFiles.Store(_Env, journal, run.Draft.ToArguments(_ResultsDirectory()), run.Model, secrets, new Dictionary<string, string>());
                run.Journal = journal.Path;
                _Post(() => run.JournalPath = journal.Path);
                return journal;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        private void End(RunHandle run, RunStateEnum state, EvaluationReport? report, string? path, string? error)
        {
            run.State = state;
            run.FinishedUtc = DateTime.UtcNow;
            run.Report = report;
            run.ReportPath = path;
            run.Error = error;
            if (run.JournalPath != null && !File.Exists(run.JournalPath)) run.JournalPath = null;
            Raise(run);
            RaiseFinished(run);
            Pump();
        }

        private static void AddFailures(RunHandle run, TrialEvent trial)
        {
            if (trial.Result == null) return;
            string head = trial.CaseId + " trial " + trial.Trial.ToString(CultureInfo.InvariantCulture);
            if (trial.Result.Status == TrialStatusEnum.Error)
            {
                run.AddFailure(new RunFailure { Text = head + ": error", Detail = TuiText.Truncate(TuiText.Plain(trial.Result.Error ?? trial.Message), 200), IsError = true });
                return;
            }
            foreach (CheckResult check in trial.Result.Checks.Where(c => c.Required && c.Status == CheckStatusEnum.Failed))
                run.AddFailure(new RunFailure { Text = head + ": " + check.Id, Detail = TuiText.Truncate(TuiText.Plain(check.Evidence), 200) });
        }

        private async Task<string> WriteReportsAsync(EvaluationReport report)
        {
            string dir = _ResultsDirectory();
            Directory.CreateDirectory(dir);
            string baseName = ReportFileNames.BaseName(report.StartedUtc, report.Subject.Model, report.Settings.Label);
            string json = Path.Combine(dir, baseName + ".json");
            int n = 2;
            while (File.Exists(json))
            {
                json = Path.Combine(dir, baseName + "-" + n.ToString(CultureInfo.InvariantCulture) + ".json");
                n++;
            }
            string md = Path.ChangeExtension(json, ".md");
            await JsonReportWriter.WriteFileAsync(report, json, CancellationToken.None).ConfigureAwait(false);
            await File.WriteAllTextAsync(md, MarkdownReportWriter.Render(report), new UTF8Encoding(false), CancellationToken.None).ConfigureAwait(false);
            return json;
        }

        private void Raise(RunHandle run)
        {
            Action<RunHandle>? h = Changed;
            if (h != null) h(run);
        }

        private void RaiseFinished(RunHandle run)
        {
            Action<RunHandle>? h = Finished;
            if (h != null) h(run);
        }
    }
}

namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Graders;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;
    using Waffle.Subjects;
    using RunJournalEntry = Waffle.Journaling.RunJournalEntry;
    using Waffle.Telemetry;

    /// <summary>
    /// Runs evaluations of API subjects inside the server.
    /// </summary>
    public sealed class ServerRunExecutor : IRunExecutor
    {
        private readonly SubjectService _Subjects;
        private readonly LoggingModule _Logging;
        private readonly ModelRequestLimiter _Limiter;

        /// <inheritdoc />
        public string Kind
        {
            get { return "server"; }
        }

        /// <summary>
        /// Limiter shared by all runs.
        /// </summary>
        public ModelRequestLimiter Limiter
        {
            get { return _Limiter; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="subjects">Subjects, which know the keys.</param>
        /// <param name="settings">Settings of runs.</param>
        /// <param name="logging">Log.</param>
        public ServerRunExecutor(SubjectService subjects, RunsSettings settings, LoggingModule logging)
        {
            _Subjects = Require.NotNull(subjects, nameof(subjects));
            _Limiter = new ModelRequestLimiter(Require.NotNull(settings, nameof(settings)));
            _Logging = Require.NotNull(logging, nameof(logging));
        }

        /// <inheritdoc />
        public Task<IReadOnlyList<RunExecutorOption>> OptionsAsync(RunWork work, CancellationToken token)
        {
            Require.NotNull(work, nameof(work));
            return Task.FromResult<IReadOnlyList<RunExecutorOption>>(new List<RunExecutorOption> { new RunExecutorOption { Executor = Kind, Name = "Server", Eligible = true } });
        }

        /// <inheritdoc />
        public async Task<RunOutcome> ExecuteAsync(RunExecution execution, CancellationToken token)
        {
            Require.NotNull(execution, nameof(execution));
            List<string> secrets = new List<string>();
            List<IDisposable> owned = new List<IDisposable>();
            try
            {
                return await ExecuteAsync(execution, secrets, owned, token).ConfigureAwait(false);
            }
            finally
            {
                foreach (IDisposable item in owned) item.Dispose();
            }
        }

        private async Task<RunOutcome> ExecuteAsync(RunExecution execution, List<string> secrets, List<IDisposable> owned, CancellationToken token)
        {
            // The model that was judged is the one of the report when stored conversations are judged again.
            string? model = execution.ReplayOf?.Subject.Model ?? execution.Subject?.Model;
            IJudge? judge = execution.Judge == null || execution.JudgeSubject == null ? null : await JudgeAsync(new RunJudge(execution.Judge, execution.JudgeSubject), model, secrets, owned, token).ConfigureAwait(false);
            if (execution.ReplayOf != null)
            {
                EvaluationReport replay = await new WaffleEvaluator().ReplayAsync(execution.ReplayOf, judge, execution.Suites, token).ConfigureAwait(false);
                return new RunOutcome(replay.Complete ? RunStateEnum.Completed : RunStateEnum.Incomplete, replay);
            }
            Subject stored = execution.Subject ?? throw new InvalidOperationException("The run has no subject.");
            ISubject subject = await BuildAsync(stored, secrets, token).ConfigureAwait(false);
            owned.Add(subject);
            EvaluationRequest request = EvaluationRequestBuilder.Build(execution.Run.Selection, execution.Profile, execution.Settings, execution.Suites, stored);
            request.Subject = subject;
            request.Judge = judge;
            foreach (KeyValuePair<string, RunJudge> named in execution.NamedJudges) request.Judges[named.Key] = await JudgeAsync(named.Value, model, secrets, owned, token).ConfigureAwait(false);
            request.SecretValues = secrets;
            request.RunId = execution.Run.Id;
            request.Label = execution.Run.Name;
            request.Labels = new Dictionary<string, string>(execution.Run.Labels);
            request.Transcripts = Retention(execution.Run);
            return await EvaluateAsync(execution, request, token).ConfigureAwait(false);
        }

        /// <summary>
        /// Which conversations a run keeps: all at the level `full`, those of failed trials at `standard`, and none at `summary`
        /// or when the run may not keep content.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>Retention.</returns>
        internal static TranscriptRetentionEnum Retention(Run run)
        {
            Require.NotNull(run, nameof(run));
            if (!run.CaptureContent || run.TelemetryLevel == "summary") return TranscriptRetentionEnum.None;
            return run.TelemetryLevel == "full" ? TranscriptRetentionEnum.All : TranscriptRetentionEnum.Failed;
        }

        /// <summary>
        /// How a run is recorded.
        /// </summary>
        /// <param name="run">Run.</param>
        /// <returns>Options.</returns>
        internal static TelemetryOptions Telemetry(Run run)
        {
            Require.NotNull(run, nameof(run));
            return new TelemetryOptions
            {
                Level = Enum.TryParse<TelemetryLevelEnum>(run.TelemetryLevel, true, out TelemetryLevelEnum level) && Enum.IsDefined(level) ? level : TelemetryLevelEnum.Standard,
                // Null keeps what the level says: all content at full, that of failed trials at standard.
                CaptureContent = run.CaptureContent ? null : false,
                Transcripts = Retention(run),
                // Each start of the run is a part, so that its records get ids of their own.
                Part = Math.Max(0, run.Epoch - 1)
            };
        }

        /// <summary>
        /// Remove texts that can quote a prompt or a reply.
        /// </summary>
        /// <param name="trial">Trial.</param>
        internal static void RemoveContent(TrialResult trial)
        {
            Require.NotNull(trial, nameof(trial));
            if (trial.Error != null) trial.Error = "removed";
            foreach (CheckResult check in trial.Checks) check.Evidence = null;
        }

        /// <summary>
        /// Trials that run again when a user continues an incomplete run.
        /// </summary>
        /// <param name="entries">Journal.</param>
        /// <returns>Trials that ended with an error if errors ended the run, or 0.</returns>
        internal static int TrialsToRepeat(IReadOnlyList<RunJournalEntry> entries)
        {
            if (Require.NotNull(entries, nameof(entries)).Count < 1) return 0;
            RunJournalSummary summary = new RunJournalSummary(entries);
            return summary.EndedByErrors ? summary.RepeatableTrials : 0;
        }

        private async Task<RunOutcome> EvaluateAsync(RunExecution execution, EvaluationRequest request, CancellationToken token)
        {
            Run run = execution.Run;
            RunnerPauseGate gate = new RunnerPauseGate();
            RunEventWriter events = new RunEventWriter(execution, _Logging);
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            RunJournalStore journal = new RunJournalStore(execution, run.CaptureContent, () => Stop(stop));
            request.Limiter = new PausingLimiter(gate, _Limiter);
            using CancellationTokenRegistration pause = execution.PauseRequested.Register(() =>
            {
                events.Add("pause", "info", "No new trials start. Active trials are finished.");
                gate.Pause(() => Stop(stop));
            });
            WaffleEvaluator evaluator = new WaffleEvaluator();
            evaluator.Events.TrialStarted = e => gate.BeginTrial();
            evaluator.Events.Retry = e => events.Add("retry", "warning", run.CaptureContent ? e.Message : "A request was sent again.");
            evaluator.Events.Error = e => events.Add("error", "error", e.CaseId + " trial " + e.Trial + (run.CaptureContent ? ": " + e.Message : ""));
            request.TelemetrySink = new ServerTelemetrySink(execution);
            request.Telemetry = Telemetry(run);
            EvaluatorProgress progress = new EvaluatorProgress(execution, gate.EndTrial);
            try
            {
                List<RunJournalEntry> entries = await journal.ReadAsync(token).ConfigureAwait(false);
                bool resumed = entries.Count > 0;
                int repeat = execution.ContinuesIncomplete ? TrialsToRepeat(entries) : 0;
                request.RetryErroredTrials = repeat > 0;
                events.Add(resumed ? "resumed" : "state", "info", repeat > 0 ? "The run continues from its journal and repeats " + repeat + " trials that had ended with an error." : resumed ? "The run continues from its journal." : "The run started.");
                if (!resumed) request.Journal = journal;
                EvaluationReport report = resumed
                    ? await evaluator.ResumeAsync(request, journal, progress, stop.Token).ConfigureAwait(false)
                    : await evaluator.RunAsync(request, progress, stop.Token).ConfigureAwait(false);
                if (journal.Lost) throw new OperationCanceledException("Another attempt took over the run.");
                if (!report.Complete)
                {
                    // The scheduler knows whether the run was cancelled or the server stops.
                    token.ThrowIfCancellationRequested();
                    if (stop.IsCancellationRequested) return new RunOutcome(RunStateEnum.Paused, null);
                    events.Add("limit", "warning", report.IncompleteReason);
                }
                foreach (string warning in report.Warnings.Take(200)) events.Add("warning", "warning", warning);
                if (!run.CaptureContent) foreach (TrialResult trial in report.Cases.SelectMany(c => c.Trials)) RemoveContent(trial);
                return new RunOutcome(report.Complete ? RunStateEnum.Completed : RunStateEnum.Incomplete, report);
            }
            finally
            {
                await events.CompleteAsync().ConfigureAwait(false);
            }
        }

        private async Task<IJudge> JudgeAsync(RunJudge judge, string? model, List<string> secrets, List<IDisposable> owned, CancellationToken token)
        {
            // The judge disposes its subject.
            SubjectJudge ret = new SubjectJudge(await BuildAsync(judge.Subject, secrets, token).ConfigureAwait(false), new JudgeOptions
            {
                Family = judge.Judge.Family,
                Kappa = judge.Judge.Kappa,
                MaxRetries = judge.Judge.MaxRetries,
                MaxTokens = judge.Judge.MaxTokens,
                SubjectModel = model,
                SubjectFamily = ModelFamily.Detect(model)
            });
            owned.Add(ret);
            return ret;
        }

        private async Task<ISubject> BuildAsync(Subject subject, List<string> secrets, CancellationToken token)
        {
            SubjectBuildResult built = SubjectFactory.Create(await _Subjects.BuildSpecAsync(subject, token).ConfigureAwait(false), name => null, null);
            secrets.AddRange(built.SecretValues.Where(s => !secrets.Contains(s)));
            return built.Subject ?? throw new Waffle.Exceptions.WaffleConfigurationException("The subject " + subject.Name + " could not be built.");
        }

        private static void Stop(CancellationTokenSource source)
        {
            try
            {
                source.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The run ended at the same moment.
            }
        }
    }
}

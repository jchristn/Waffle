namespace Waffle.Server.Core.Runs
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using SyslogLogging;
    using Waffle.Configuration;
    using Waffle.Graders;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Core.Settings;
    using Waffle.Subjects;
    using Waffle.Telemetry;
    using PerformanceSample = Waffle.Server.Core.Models.PerformanceSample;
    using RunJournalEntry = Waffle.Journaling.RunJournalEntry;

    /// <summary>
    /// Runs evaluations of API subjects inside the server.
    /// </summary>
    public sealed class ServerRunExecutor : IRunExecutor
    {
        private readonly SubjectService _Subjects;
        private readonly LoggingModule _Logging;
        private readonly ModelRequestLimiter _Limiter;
        private readonly RunsSettings _Settings;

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
            _Settings = Require.NotNull(settings, nameof(settings));
            _Limiter = new ModelRequestLimiter(settings);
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
            request.LimitsCoverSteps = true;
            if (PerformanceStep.IsOn(execution.Profile))
            {
                if (PerformanceStep.CanMeasure(stored)) request.Performance = PerformanceStep.Request(execution.Settings, _Settings, execution.Run);
                else request.SkippedSteps[RunStepEnum.Performance] = PerformanceStep.HarnessReason;
            }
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
        /// Remove texts that can quote a prompt or a reply, also from the sentences of the report.
        /// </summary>
        /// <param name="report">Report.</param>
        internal static void RemoveContent(EvaluationReport report)
        {
            Require.NotNull(report, nameof(report));
            foreach (TrialResult trial in report.Cases.SelectMany(c => c.Trials)) RemoveContent(trial);
            if (report.Performance != null)
            {
                PerformanceContent.RemoveFromWarnings(report);
                PerformanceContent.Remove(report.Performance);
            }
            foreach (ReportMessage message in report.Messages ?? new List<ReportMessage>())
            {
                string before = message.Text;
                // Its reasons are Waffle's own, now that the errors of the endpoint are out.
                if (message.Code == ReportMessageCodes.StepIncomplete) continue;
                if (!message.Parameters.Remove("error", out string? error) || error.Length < 1) continue;
                message.Text = before.Replace(error, "removed", StringComparison.Ordinal);
                if (report.IncompleteReason == before) report.IncompleteReason = message.Text;
                for (int i = 0; i < report.Warnings.Count; i++) if (report.Warnings[i] == before) report.Warnings[i] = message.Text;
            }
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
                events.Add("pause", "info", new RunMessage(RunMessageCodes.PauseRequested, "No new trials start. Active trials are finished."));
                gate.Pause(() => Stop(stop));
            });
            WaffleEvaluator evaluator = new WaffleEvaluator();
            EvaluatorProgress progress = new EvaluatorProgress(execution, gate.EndTrial, () => stop.IsCancellationRequested);
            evaluator.Events.TrialStarted = e =>
            {
                gate.BeginTrial();
                progress.TrialStarted();
            };
            evaluator.Events.Retry = e =>
            {
                progress.Retried();
                events.Add("retry", "warning", Describe(RunMessageCodes.RequestRetried, run.CaptureContent ? e.Message : "A request was sent again.", e, run.CaptureContent), e.CaseId, e.Trial);
            };
            evaluator.Events.Error = e => events.Add("error", "error", Describe(RunMessageCodes.TrialFailed, e.CaseId + " trial " + e.Trial + (run.CaptureContent ? ": " + e.Message : ""), e, run.CaptureContent), e.CaseId, e.Trial);
            evaluator.Events.TrialMeasured = m => progress.TrialEnded();
            if (request.Performance != null) request.Performance.Progress = progress;
            request.TelemetrySink = new ServerTelemetrySink(execution);
            request.Telemetry = Telemetry(run);
            try
            {
                List<RunJournalEntry> entries = await journal.ReadAsync(token).ConfigureAwait(false);
                bool resumed = entries.Count > 0;
                int repeat = execution.ContinuesIncomplete ? TrialsToRepeat(entries) : 0;
                request.RetryErroredTrials = repeat > 0;
                events.Add(resumed ? "resumed" : "state", "info", Started(resumed, repeat));
                if (!resumed) request.Journal = journal;
                // What an earlier attempt measured is measured again, and would otherwise be listed twice.
                if (resumed && request.Performance != null && !entries.Exists(e => e.Performance?.Complete == true))
                    await execution.WriteAsync(new WriteBatch().DeleteChildren<PerformanceSample>(run.Id).DeleteChildren<PerformanceSummary>(run.Id), new List<string> { "performance" }, token).ConfigureAwait(false);
                EvaluationReport report = resumed
                    ? await evaluator.ResumeAsync(request, journal, progress, stop.Token).ConfigureAwait(false)
                    : await evaluator.RunAsync(request, progress, stop.Token).ConfigureAwait(false);
                if (journal.Lost) throw new OperationCanceledException("Another attempt took over the run.");
                // A run that is paused or cancelled has no conclusions yet, but what it finished counts.
                ReportMessage? unmeasured = PerformanceStep.Problem(report);
                bool stopped = (!report.Complete || unmeasured != null) && stop.IsCancellationRequested;
                // The trace has the bodies. In the report they would only be repeated.
                if (report.Performance != null) PerformanceContent.RemoveBodies(report.Performance);
                if (!run.CaptureContent) RemoveContent(report);
                else PerformanceContent.RemoveFromWarnings(report);
                if (!stopped)
                {
                    List<RunMessage> messages = RunMessage.From(report.Messages, report.Warnings.Append(report.IncompleteReason));
                    if (!report.Complete) events.Add("limit", "warning", Find(messages, report.IncompleteReason));
                    foreach (string warning in report.Warnings.Take(200)) events.Add("warning", "warning", Find(messages, warning));
                }
                // The scores are final without the measurement, but the run was asked for both and can be continued.
                RunStateEnum state = report.Complete && unmeasured == null ? RunStateEnum.Completed : !stopped ? RunStateEnum.Incomplete : token.IsCancellationRequested ? RunStateEnum.Cancelled : RunStateEnum.Paused;
                if (state == RunStateEnum.Paused)
                {
                    // The evaluator only knows that it was stopped.
                    report.Messages?.RemoveAll(m => m.Code == ReportMessageCodes.Canceled);
                    report.IncompleteReason = null;
                    PerformanceStep.ForgetProblem(report);
                }
                return new RunOutcome(state, report);
            }
            finally
            {
                await events.CompleteAsync().ConfigureAwait(false);
            }
        }

        private static RunMessage Started(bool resumed, int repeat)
        {
            if (repeat > 0)
            {
                RunMessage ret = new RunMessage(RunMessageCodes.RunResumedRepeating, "The run continues from its journal and repeats " + repeat + " trials that had ended with an error.");
                ret.Parameters["trials"] = repeat.ToString(CultureInfo.InvariantCulture);
                return ret;
            }
            return resumed ? new RunMessage(RunMessageCodes.RunResumed, "The run continues from its journal.") : new RunMessage(RunMessageCodes.RunStarted, "The run started.");
        }

        private static RunMessage Describe(string code, string? text, TrialEvent e, bool content)
        {
            RunMessage ret = new RunMessage { Code = code, Text = text ?? "" };
            ret.Parameters["case"] = e.CaseId;
            ret.Parameters["trial"] = e.Trial.ToString(CultureInfo.InvariantCulture);
            if (e.Attempt != null) ret.Parameters["attempt"] = e.Attempt.Value.ToString(CultureInfo.InvariantCulture);
            if (e.MaxRetries != null) ret.Parameters["maxRetries"] = e.MaxRetries.Value.ToString(CultureInfo.InvariantCulture);
            ret.Parameters["errorClass"] = ServerJson.EnumText(e.Failure ?? SubjectFailureEnum.Unknown);
            // An error can quote a prompt or a reply.
            if (content && e.Error != null) ret.Parameters["error"] = e.Error;
            return ret;
        }

        private static RunMessage Find(List<RunMessage> messages, string? text)
        {
            // A warning without a code is shown as it is.
            return messages.Find(m => m.Text == text) ?? new RunMessage { Text = text ?? "" };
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

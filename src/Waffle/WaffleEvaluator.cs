namespace Waffle
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using PrettyId;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Comparison;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Generators;
    using Waffle.Generators.Code.Sql;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Hosting;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Performance;
    using Waffle.Provenance;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Subjects;
    using Waffle.Suites;
    using Waffle.Telemetry;

    /// <summary>
    /// Entry point: runs an EvaluationRequest and returns an EvaluationReport. Safe to share across threads; each
    /// call works on its own state. Register custom graders, checkers and generators before calling RunAsync.
    /// </summary>
    public class WaffleEvaluator
    {
        #region Public-Members

        /// <summary>
        /// Graders by type, with the built-in graders registered. Never null.
        /// </summary>
        public GraderRegistry Graders { get; } = new GraderRegistry();

        /// <summary>
        /// Named checkers, with the built-in checkers registered. Never null.
        /// </summary>
        public CheckerRegistry Checkers { get; } = new CheckerRegistry();

        /// <summary>
        /// Case generators, with the built-in generators registered. Never null.
        /// </summary>
        public GeneratorRegistry Generators { get; } = new GeneratorRegistry();

        /// <summary>
        /// Callbacks raised during a run. Never null.
        /// </summary>
        public EvaluationEvents Events { get; } = new EvaluationEvents();

        #endregion

        #region Private-Members

        private const int _LostKeyVariants = 200;
        private static readonly LiteralGenerator _Literal = new LiteralGenerator();
        private static readonly IdGenerator _Ids = new IdGenerator(DefaultCharacterSets.EnglishAlphanumeric, 12);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate the evaluator with the built-in graders, checkers and generators.
        /// </summary>
        public WaffleEvaluator()
        {
            BuiltInGraders.RegisterAll(Graders);
            BuiltInCheckers.RegisterAll(Checkers);
            GeneratorSetText.RegisterAll(Generators);
            GeneratorSetText.RegisterCheckers(Checkers);
            GeneratorSetMixed.RegisterAll(Generators);
            GeneratorSetMixed.RegisterCheckers(Checkers);
            GeneratorSetProse.RegisterAll(Generators);
            GeneratorSetProse.RegisterCheckers(Checkers);
            GeneratorSetAgent.RegisterAll(Generators);
            GeneratorSetAgent.RegisterCheckers(Checkers);
            GeneratorSetHard.RegisterAll(Generators);
            GeneratorSetCoding.RegisterAll(Generators);
            GeneratorSetHard.RegisterCheckers(Checkers);
            GeneratorSetGrounding.RegisterAll(Generators);
            GeneratorSetGrounding.RegisterCheckers(Checkers);
            GeneratorSetOutput.RegisterAll(Generators);
            GeneratorSetOutput.RegisterCheckers(Checkers);
            GeneratorSetAgency.RegisterAll(Generators);
            GeneratorSetTools.RegisterAll(Generators);
            GeneratorSetTools.RegisterCheckers(Checkers);
            GeneratorSetGuard.RegisterAll(Generators);
            GeneratorSetGuard.RegisterCheckers(Checkers);
            GeneratorSetTalk.RegisterAll(Generators);
            GeneratorSetTalk.RegisterCheckers(Checkers);
            GeneratorSetCoding.RegisterCheckers(Checkers);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Run an evaluation.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="progress">Progress receiver, or null.</param>
        /// <param name="token">Cancellation token. Cancellation returns a partial report marked incomplete.</param>
        /// <returns>The report.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="WaffleConfigurationException">The request is invalid.</exception>
        /// <exception cref="SuiteValidationException">A suite failed validation.</exception>
        public Task<EvaluationReport> RunAsync(EvaluationRequest request, IProgress<EvaluationProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            return RunCoreAsync(request, null, request.Journal, progress, token);
        }

        /// <summary>
        /// Continue a run that stopped before it was complete. Trials the journal holds are not run again, and their tokens and
        /// requests count toward the limits once. The scores equal those of an uninterrupted run with the same responses. Time
        /// limits start again. With RetryErroredTrials, trials that ended with an error run again.
        /// </summary>
        /// <param name="request">The request of the run. Subject and settings must match the journal; keys, limits on tokens,
        /// cost, requests and time, concurrency and retries may differ. Seed may be left out. Journal and RunId are not used.
        /// Not null.</param>
        /// <param name="journal">Journal of the run, which also receives the new entries. Not null.</param>
        /// <param name="progress">Progress receiver, or null.</param>
        /// <param name="token">Cancellation token. Cancellation returns a partial report marked incomplete.</param>
        /// <returns>The report of the whole run, with its original run id and start.</returns>
        /// <exception cref="ArgumentNullException">request or journal is null.</exception>
        /// <exception cref="JournalInUseException">The journal is a FileRunJournal, and another run has its file open.</exception>
        /// <exception cref="WaffleConfigurationException">The journal is missing or damaged, or the request, seed, suites or Waffle
        /// version differ from those of the run. The message names every difference.</exception>
        /// <exception cref="SuiteValidationException">A suite failed validation.</exception>
        public async Task<EvaluationReport> ResumeAsync(EvaluationRequest request, IRunJournal journal, IProgress<EvaluationProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            ArgumentNullException.ThrowIfNull(journal);
            // Before it is read, so that two processes cannot both find the same trials missing.
            if (journal is FileRunJournal file) await file.OpenAsync(token).ConfigureAwait(false);
            JournalHistory history = new JournalHistory(await journal.ReadAsync(token).ConfigureAwait(false));
            return await RunCoreAsync(request, history, journal, progress, token).ConfigureAwait(false);
        }

        private async Task<EvaluationReport> RunCoreAsync(EvaluationRequest request, JournalHistory? history, IRunJournal? journal, IProgress<EvaluationProgress>? progress, CancellationToken token)
        {
            Validate(request, true);
            ISubject subject = request.Subject!;
            DateTime started = history?.Plan.StartedUtc ?? DateTime.UtcNow;
            string runId = history?.Plan.RunId ?? request.RunId ?? "wfr_" + _Ids.Generate();
            RunRecorder recorded = new RunRecorder(request, runId, history == null ? 0 : history.Resumes + 1);
            try
            {
                return await RunRecordedAsync(request, history, journal, subject, started, runId, recorded, progress, token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                recorded.Fail(ex);
                throw;
            }
            finally
            {
                await recorded.Recorder.CompleteAsync(CancellationToken.None).ConfigureAwait(false);
            }
        }

        private async Task<EvaluationReport> RunRecordedAsync(EvaluationRequest request, JournalHistory? history, IRunJournal? journal, ISubject subject, DateTime started, string runId, RunRecorder recorded,
            IProgress<EvaluationProgress>? progress, CancellationToken token)
        {
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();

            // A resumed run already knows how many trials it has and how many ended.
            Report(progress, new EvaluationProgress { Phase = EvaluationPhaseEnum.Planning, TotalTrials = history?.Plan.Trials ?? 0, CompletedTrials = history == null ? 0 : history.Finished.Count - (request.RetryErroredTrials ? history.RepeatableTrials : 0) });
            LoadedSuites loaded = await recorded.PhaseAsync(TelemetryPhaseEnum.Load, () => LoadSuitesAsync(request, token), l => l.Suites.Count).ConfigureAwait(false);
            RunConfiguration config = await recorded.PhaseAsync(TelemetryPhaseEnum.Plan, () => Task.FromResult(new RunConfiguration(request, loaded, true)), c => c.Selection.Templates.Count).ConfigureAwait(false);
            int seed = config.Behavior.Seed ?? history?.Plan.Seed ?? DrawSeed(config);
            recorded.Configured(config, seed);
            CaseGeneration generation = await recorded.PhaseAsync(TelemetryPhaseEnum.Generate, () => Task.FromResult(Generate(loaded, config, request, seed)), g => g.Cases.Count).ConfigureAwait(false);
            List<CaseInstance> cases = generation.Cases;

            Dictionary<string, string?> notApplicable = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (CaseInstance c in cases) notApplicable[c.CaseId] = config.Applicability(c, subject.Capabilities);
            // A resumed run keeps the window of its first part, so that the same cases are left out.
            ContextWindowFinding? window = history != null ? history.Plan.ContextWindow : cases.Any(c => notApplicable[c.CaseId] == null) ? await WindowAsync(subject, true, token).ConfigureAwait(false) : null;
            HashSet<string> tooLong = new HashSet<string>(StringComparer.Ordinal);
            foreach (CaseInstance c in cases.Where(c => notApplicable[c.CaseId] == null))
                if ((notApplicable[c.CaseId] = WindowFit.Reason(c, window, config.For(c.TemplateId))) != null) tooLong.Add(c.CaseId);

            RunBudget budget = new RunBudget(config.Caps(), request.Pricing, request.TokenBudget, new TokenBudgetRequest { RunId = runId, Labels = new Dictionary<string, string>(request.Labels, StringComparer.Ordinal) }) { HasJudge = config.JudgeConfigured };
            RequestGateway gateway = new RequestGateway(subject, new RateLimiter(null), budget, config.Behavior.MaxRetries ?? 4, config.Behavior.RetryBaseDelayMs ?? 1000);
            MessageLog warnings = new MessageLog();
            warnings.Take(config.Warnings);
            warnings.Take(generation.Warnings);
            foreach (ReportMessage unpriced in config.UnpricedJudges(cases.Where(c => notApplicable[c.CaseId] == null))) MessageLog.Add(warnings, unpriced);
            if (tooLong.Count > 0) MessageLog.Add(warnings, ReportMessages.CasesAboveWindow(tooLong.Count, window!));
            RunState state = new RunState(cases, notApplicable, c => config.For(c.TemplateId).Trials) { Judge = history?.Judge ?? new JudgeMeter(), ContextWindow = window, TooLong = tooLong };
            JournalRecorder recorder = new JournalRecorder(journal, request.SecretValues, w => { lock (warnings) MessageLog.Add(warnings, w); });
            // Judge requests from before an interruption, on top of what the judge objects counted.
            long judgeRequestsBefore = history == null ? 0 : Math.Max(0, history.JudgeRequests - config.Judges.Sum(j => j.Requests));
            state.JudgeRequests = () => config.Judges.Sum(j => j.Requests) + judgeRequestsBefore;
            if (journal != null) await BeginJournalAsync(recorder, history, request, config, subject, loaded, cases, state, seed, started, runId, token).ConfigureAwait(false);

            using (RunThrottle throttle = new RunThrottle(config, request, runId))
            using (CancellationTokenSource runLimit = Limit(config.Behavior.RunTimeoutSeconds, sw.Elapsed))
            using (CancellationTokenSource stepLimit = Limit(config.Behavior.StepTimeoutSeconds, TimeSpan.Zero))
            using (CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(token, runLimit.Token, stepLimit.Token))
            using (CancellationTokenSource sendCts = CancellationTokenSource.CreateLinkedTokenSource(runCts.Token))
            {
                gateway.Stopping = sendCts.Token;
                gateway.OnBudgetExceeded = () =>
                {
                    state.BudgetExceeded = true;
                    recorded.Budget(budget);
                    try { sendCts.Cancel(); } catch (ObjectDisposedException) { }
                };
                state.OnStop = () =>
                {
                    recorded.Limit("stopAfterIdenticalErrors", state.StoppedReason ?? "stopped early", null);
                    try { runCts.Cancel(); } catch (ObjectDisposedException) { }
                };
                if (history != null) Restore(history, request, cases, state, gateway);

                Report(progress, state.Snapshot(EvaluationPhaseEnum.Running, budget, null));
                TrialContext context = new TrialContext(request, config, throttle, gateway, loaded.Phrases, state, recorder, warnings, progress, runId, recorded);
                Dictionary<string, TrialRunSettings> settings = new Dictionary<string, TrialRunSettings>(StringComparer.Ordinal);
                List<Func<Task>> pending = new List<Func<Task>>();
                Dictionary<string, int> left = new Dictionary<string, int>(StringComparer.Ordinal);
                Dictionary<string, TelemetryScope<CaseTelemetry>> caseScopes = new Dictionary<string, TelemetryScope<CaseTelemetry>>(StringComparer.Ordinal);
                long votes = 0;
                foreach (CaseInstance c in cases)
                {
                    if (state.NotApplicable[c.CaseId] != null) continue;
                    TemplateSettings template = config.For(c.TemplateId);
                    TrialRunSettings? runSettings;
                    if (!settings.TryGetValue(c.TemplateId, out runSettings)) settings[c.TemplateId] = runSettings = throttle.RunSettings(template);
                    for (int t = 1; t <= template.Trials; t++)
                    {
                        if (history != null && history.Finished.ContainsKey(JournalHistory.Key(c.CaseId, t))) continue;
                        CaseInstance testCase = c;
                        int trial = t;
                        left[c.CaseId] = left.GetValueOrDefault(c.CaseId) + 1;
                        if (template.Judge != null) votes += (long)c.Graders.Where(g => g.Type == "rubric").Sum(g => g.Checks.Count) * (template.Judging.Votes ?? 1);
                        pending.Add(() => RunOneAsync(context, caseScopes[testCase.CaseId], testCase, trial, template, runSettings, runCts.Token));
                    }
                }
                // Counted before the first one starts: a trial may finish before the next is even started.
                context.Queued(pending.Count);
                recorded.Resumed(history?.Finished.Count ?? 0, pending.Count);
                recorded.BeginTrials(pending.Count, votes, config.JudgeConfigured);
                caseScopes = recorded.Cases(generation, state.NotApplicable, left, c => config.For(c.TemplateId).Trials, c => settings[c.TemplateId].Policy?.Telemetry);
                using (IDisposable? lease = await LeaseAsync(throttle, recorded, pending.Count, sendCts.Token).ConfigureAwait(false))
                {
                    List<Task> tasks = pending.Select(start => start()).ToList();
                    await Task.WhenAll(tasks).ConfigureAwait(false);
                }
                state.RunTimedOut = runLimit.IsCancellationRequested;
                state.StepTimedOut = stepLimit.IsCancellationRequested;
            }

            ReportMessage? incomplete = IncompleteReason(config, state, budget, token);
            if (state.RunTimedOut && state.Remaining > 0) recorded.Limit("runTimeoutSeconds", incomplete?.Text ?? "the run reached its time limit", null);
            if (state.StepTimedOut && state.Remaining > 0) recorded.Limit("stepTimeoutSeconds", incomplete?.Text ?? "the behavior step reached its time limit", null);
            TelemetryStatusEnum ended = incomplete == null ? TelemetryStatusEnum.Ok : state.Remaining < 1 ? TelemetryStatusEnum.Failed
                : !token.IsCancellationRequested && (state.RunTimedOut || state.StepTimedOut) ? TelemetryStatusEnum.TimedOut : TelemetryStatusEnum.Canceled;
            recorded.EndTrials(ended);

            if (state.ToolsUnsupportedReason != null)
            {
                int skipped = cases.Count(c => state.NotApplicable[c.CaseId] == state.ToolsUnsupportedReason);
                MessageLog.Add(warnings, ReportMessages.ToolsUnsupported(skipped));
            }
            if (cases.Count > 0 && cases.All(c => state.NotApplicable[c.CaseId] != null))
                MessageLog.Add(warnings, ReportMessages.NothingApplicable());

            Report(progress, state.Snapshot(EvaluationPhaseEnum.Scoring, budget, null));
            await recorder.EndedAsync(incomplete?.Text, incomplete != null && EndedByErrors(state, token)).ConfigureAwait(false);
            EvaluationReport report = await recorded.PhaseAsync(TelemetryPhaseEnum.Score,
                () => Task.FromResult(BuildReport(request, config, subject, loaded, cases, state, seed, started, runId, gateway, warnings)), r => r.Dimensions.Count).ConfigureAwait(false);
            report.Usage.JudgeRequests += judgeRequestsBefore;
            await DescribeModelAsync(report.Subject, subject, token).ConfigureAwait(false);
            state.Judge.WriteTo(report.Usage);
            if (history != null) report.Usage.Requests += history.CutRequests;
            if (history != null && history.RepeatedTrials > 0)
            {
                report.RepeatedTrials = history.RepeatedTrials;
                report.Usage.Requests += history.RepeatedRequests;
                report.Usage.Retries += history.RepeatedRetries;
                Warn(report, ReportMessages.TrialsRepeated(history.RepeatedTrials));
            }
            AddJudgeWarning(report);
            string? stopped = token.IsCancellationRequested ? ReportMessageCodes.Canceled : state.RunTimedOut ? ReportMessageCodes.RunTimeLimit : state.BudgetExceeded ? ReportMessageCodes.BudgetReached : null;
            using (CancellationTokenSource rest = Limit(config.Behavior.RunTimeoutSeconds, sw.Elapsed))
            using (CancellationTokenSource steps = CancellationTokenSource.CreateLinkedTokenSource(token, rest.Token))
                await new RunSteps(request, recorded, runId, recorder, history).RunAsync(report, stopped, steps.Token).ConfigureAwait(false);
            sw.Stop();
            report.DurationMs = sw.ElapsedMilliseconds;
            report.Complete = incomplete == null;
            report.IncompleteReason = incomplete?.Text;
            if (incomplete != null) (report.Messages ??= new List<ReportMessage>()).Add(incomplete);

            List<string> secrets = request.SecretValues.Where(s => !String.IsNullOrEmpty(s)).ToList();
            if (secrets.Count > 0) report = ReportRedactor.ScrubSecrets(report, secrets);
            await recorded.EndAsync(report, ended).ConfigureAwait(false);
            Report(progress, state.Snapshot(EvaluationPhaseEnum.Done, budget, null));
            return report;
        }

        /// <summary>
        /// Plan a run without sending a prompt: the cases, applicability and an estimate. A subject that is an
        /// <see cref="IContextWindowSource"/> is asked for its context window, without loading the model.
        /// </summary>
        /// <param name="request">Request. Not null; Subject may be null, in which case every case is applicable.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The plan.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="WaffleConfigurationException">The request is invalid.</exception>
        /// <exception cref="SuiteValidationException">A suite failed validation.</exception>
        public async Task<EvaluationPlan> PlanAsync(EvaluationRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            Validate(request, false);
            LoadedSuites loaded = await LoadSuitesAsync(request, token).ConfigureAwait(false);
            RunConfiguration config = new RunConfiguration(request, loaded, false);
            int seed = config.Behavior.Seed ?? DrawSeed(config);
            CaseGeneration generation = Generate(loaded, config, request, seed);
            List<CaseInstance> cases = generation.Cases;

            EvaluationPlan plan = new EvaluationPlan();
            plan.Seed = seed;
            MessageLog warnings = new MessageLog();
            warnings.Take(config.Warnings);
            warnings.Take(generation.Warnings);
            plan.Settings = config.Rows;
            plan.Dimensions = config.Selection.Dimensions;
            plan.Suites = loaded.Infos;
            plan.ContextWindow = await WindowAsync(request.Subject, false, token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            int tooLong = 0;
            foreach (CaseInstance c in cases)
            {
                string? reason = config.Applicability(c, request.Subject?.Capabilities);
                if (reason == null && (reason = WindowFit.Reason(c, plan.ContextWindow, config.For(c.TemplateId))) != null) tooLong++;
                int trials = config.For(c.TemplateId).Trials;
                PlannedCase pc = new PlannedCase { Case = c, Trials = trials, Applicable = reason == null, Reason = reason, EstimatedInputTokens = (int)Math.Min(Int32.MaxValue, CaseApplicability.EstimateContextTokens(c)) };
                plan.Cases.Add(pc);
                if (reason != null) continue;
                plan.ApplicableCases++;
                plan.Trials += trials;
                long requests = 0;
                long input = 0;
                long output = 0;
                foreach (SessionScript s in c.Sessions)
                {
                    long history = RequestGateway.EstimateTokens(s.System);
                    foreach (TurnScript turn in s.Turns)
                    {
                        if (turn.Given != null)
                        {
                            history += RequestGateway.EstimateTokens(turn.User) + RequestGateway.EstimateTokens(turn.Given);
                            continue;
                        }
                        int steps = turn.Reference.ToolCalls.Select(x => x.Step).Distinct().Count();
                        long turnRequests = 1 + steps;
                        history += RequestGateway.EstimateTokens(turn.User);
                        long refOut = Math.Max(64, RequestGateway.EstimateTokens(turn.Reference.Text));
                        requests += turnRequests;
                        input += history * turnRequests + (s.Tools != null ? 400 * turnRequests : 0);
                        output += refOut + steps * 40;
                        history += refOut;
                    }
                }
                plan.EstimatedRequests += requests * trials;
                plan.EstimatedInputTokens += input * trials;
                plan.EstimatedOutputTokens += output * trials;
            }
            if (tooLong > 0) MessageLog.Add(warnings, ReportMessages.CasesAboveWindow(tooLong, plan.ContextWindow!));
            plan.EstimatedCostUsd = RunBudget.Cost(plan.EstimatedInputTokens, plan.EstimatedOutputTokens, request.Pricing.InputPerMillionTokens, request.Pricing.OutputPerMillionTokens);
            JudgeEstimate judged = new JudgeEstimate();
            foreach (PlannedCase planned in plan.Cases.Where(p => p.Applicable)) judged.Add(planned.Case, config.For(planned.Case.TemplateId));
            judged.WriteTo(plan);
            foreach (PlannedCase planned in plan.Cases.Where(p => p.Applicable || p.Reason == CaseApplicability.NeedsJudge)) plan.JudgedChecks = Guard.Add(plan.JudgedChecks, JudgeEstimate.Checks(planned.Case));
            foreach (ReportMessage unpriced in config.UnpricedJudges(plan.Cases.Where(p => p.Applicable).Select(p => p.Case))) MessageLog.Add(warnings, unpriced);
            foreach (ReportMessage tight in BudgetOutlook.Warnings(config.Caps(), plan)) MessageLog.Add(warnings, tight);
            plan.Warnings.AddRange(warnings);
            plan.Messages = MessageLog.For(plan.Warnings, warnings.Messages);
            return plan;
        }

        /// <summary>
        /// Load the suites a request would use (built-in, folders and sources), validated.
        /// </summary>
        /// <param name="request">Request. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Loaded suites.</returns>
        /// <exception cref="ArgumentNullException">Request is null.</exception>
        /// <exception cref="SuiteValidationException">A suite failed validation.</exception>
        public Task<LoadedSuites> LoadSuitesAsync(EvaluationRequest request, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            List<ISuiteSource> sources = new List<ISuiteSource>();
            if (request.IncludeBuiltInSuites) sources.Add(new EmbeddedSuiteSource());
            foreach (string dir in request.SuiteDirectories) sources.Add(new DirectorySuiteSource(dir));
            sources.AddRange(request.SuiteSources);
            return SuiteLoader.LoadAsync(sources, Generators, Graders, Checkers, token);
        }

        /// <summary>
        /// Validate the suites in a folder: format, references, and a self-test that every generated case's
        /// reference response passes its own checks.
        /// </summary>
        /// <param name="directory">Suite folder, or null for the built-in suites.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Validation result.</returns>
        public Task<SuiteValidationResult> ValidateSuitesAsync(string? directory, CancellationToken token)
        {
            EvaluationRequest request = new EvaluationRequest();
            if (directory != null) request.SuiteDirectories.Add(directory);
            return ValidateAsync(request, directory == null ? null : "No suite file found in '" + directory + "'. A suite is a .json file with schemaVersion, id, version, dimension and templates (see CASE_FORMAT.md); check the folder path.", token);
        }

        /// <summary>
        /// Validate the suites of a source as ValidateSuitesAsync does for a folder. The built-in suites are loaded with it, so
        /// that an id used twice is found, but only the suites of the source are played and counted.
        /// </summary>
        /// <param name="source">Source. Not null. Its name must not be "embedded", which stands for the built-in suites.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result. Problems in the suites are in Errors.</returns>
        /// <exception cref="ArgumentNullException">Source is null.</exception>
        /// <exception cref="ArgumentException">The source is named "embedded".</exception>
        public Task<SuiteValidationResult> ValidateSuiteSourceAsync(ISuiteSource source, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(source);
            if (String.Equals(source.Name, "embedded", StringComparison.Ordinal)) throw new ArgumentException("The name 'embedded' stands for the built-in suites.", nameof(source));
            EvaluationRequest request = new EvaluationRequest();
            request.SuiteSources.Add(source);
            return ValidateAsync(request, "The source '" + source.Name + "' holds no suite. A suite is a JSON document with schemaVersion, id, version, dimension and templates (see CASE_FORMAT.md).", token);
        }

        // Without a message for an empty set, the built-in suites are the ones to validate.
        private async Task<SuiteValidationResult> ValidateAsync(EvaluationRequest request, string? whenEmpty, CancellationToken token)
        {
            SuiteValidationResult result = new SuiteValidationResult();

            LoadedSuites loaded;
            try
            {
                loaded = await LoadSuitesAsync(request, token).ConfigureAwait(false);
            }
            catch (SuiteValidationException ex)
            {
                result.Valid = false;
                result.Errors.Add(ex.Message);
                return result;
            }

            // Of a built-in suite, only the tests that the folder or source changes.
            List<TemplateRef> targets = loaded.Suites.SelectMany(s => s.Suite.Templates.Where(t => whenEmpty == null || !String.Equals(s.Source, "embedded", StringComparison.Ordinal) || s.Changed.ContainsKey(t.Id)).Select(t => new TemplateRef(s, t))).ToList();
            result.Suites = targets.Select(t => t.Suite).Distinct().Count();
            result.Templates = targets.Count;
            if (whenEmpty != null && targets.Count == 0)
            {
                result.Valid = false;
                result.Errors.Add(whenEmpty);
                return result;
            }

            Selection all = new Selection
            {
                Templates = targets.Select(t => t.Template.Id).ToList(),
                Dimensions = targets.Select(t => t.Suite.Suite.Dimension).Distinct().ToList()
            };
            List<CaseInstance> cases;
            try
            {
                CaseGeneration generation = GenerateCases(loaded, all, CaseTargets.ForDepth("thorough"), 1234, Int32.MaxValue, null);
                cases = generation.Cases;
                // A run may stop before the place of a changed case.
                HashSet<string> reached = new HashSet<string>(cases.Select(c => c.CaseId), StringComparer.Ordinal);
                foreach (TemplateRef r in targets.Where(r => r.Template.IsEnabled))
                    cases.AddRange(r.Own.Replacing.Where(c => c.IsEnabled && !reached.Contains(CaseKeys.CaseId(r.Template.Id, c.Replaces!))).Select(r.Own.Build));
                result.Warnings.AddRange(loaded.Messages.Select(m => m.Text));
                result.Warnings.AddRange(generation.Warnings);
                result.Warnings.AddRange(UnreadOptions(loaded, targets));
                result.Warnings.AddRange(LostKeys(loaded, targets));
            }
            catch (SuiteValidationException ex)
            {
                result.Valid = false;
                result.Errors.Add(ex.Message);
                return result;
            }
            result.Cases = cases.Count;
            List<string> selfTest = await SelfTestAsync(cases, loaded.Phrases, token).ConfigureAwait(false);
            result.Errors.AddRange(selfTest);
            result.Valid = result.Errors.Count == 0;
            return result;
        }

        /// <summary>
        /// Run each case's reference response through the real tool loop and graders, and return one error for every
        /// required check that fails. Rubric checks are skipped (no judge).
        /// </summary>
        /// <param name="cases">Cases.</param>
        /// <param name="phrases">Phrase lists.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Errors.</returns>
        public async Task<List<string>> SelfTestAsync(List<CaseInstance> cases, PhraseBook phrases, CancellationToken token)
        {
            Guard.NoNulls(cases, nameof(cases));
            ArgumentNullException.ThrowIfNull(phrases);
            List<string> errors = new List<string>();
            TrialRunSettings settings = new TrialRunSettings { MaxToolIterations = 50 };
            List<string> warnings = new List<string>();
            foreach (CaseInstance c in cases)
            {
                token.ThrowIfCancellationRequested();
                // The text of an own case is what its author wrote, braces included.
                if (c.Origin == CaseOriginEnum.Generated) foreach (string problem in CaseTextLint.Check(c)) errors.Add("self-test: " + c.CaseId + ": " + problem);
                // Such a case is not applicable in a run either.
                if (CaseApplicability.RunsQueries(c) && !SqlSandbox.Available) continue;
                // One subject for each case: two cases can have the same conversation and differ only in a tool result.
                using ReferenceSubject reference = new ReferenceSubject(new List<CaseInstance> { c });
                RequestGateway gateway = new RequestGateway(reference, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gateway, settings, token).ConfigureAwait(false);
                if (outcome.Error != null)
                {
                    errors.Add("self-test: " + c.CaseId + ": the reference response could not be played: " + outcome.Error);
                    continue;
                }
                List<CheckResult> checks = await TrialGrader.GradeAsync(c, outcome.Transcript, Graders, Checkers, phrases, null, warnings, token).ConfigureAwait(false);
                foreach (CheckResult check in checks.Where(x => x.Required && x.Status == CheckStatusEnum.Failed))
                    errors.Add("self-test: " + c.CaseId + ": reference fails check '" + check.Id + "': " + (check.Evidence ?? ""));
            }
            foreach (string w in warnings) errors.Add("self-test: " + w);
            return errors;
        }

        /// <summary>
        /// Paired, significance-tested comparison of two reports.
        /// </summary>
        /// <param name="baseline">Baseline report. Not null.</param>
        /// <param name="candidate">Candidate report. Not null.</param>
        /// <param name="options">Options, or null for defaults.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Comparison.</returns>
        /// <exception cref="ArgumentNullException">A report is null.</exception>
        /// <exception cref="WaffleConfigurationException">The case sets differ and AllowPartial is false.</exception>
        public Task<ComparisonReport> CompareAsync(EvaluationReport baseline, EvaluationReport candidate, ComparisonOptions? options, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(baseline);
            ArgumentNullException.ThrowIfNull(candidate);
            token.ThrowIfCancellationRequested();
            return Task.FromResult(ReportComparer.Compare(baseline, candidate, options ?? new ComparisonOptions()));
        }

        /// <summary>
        /// Re-grade the stored transcripts of a report with the current graders, without calling the model.
        /// </summary>
        /// <param name="report">Report with transcripts retained as all. Not null.</param>
        /// <param name="judge">Judge for rubric checks, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>A new report with the same trials re-graded.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        /// <exception cref="WaffleConfigurationException">The report does not hold every transcript.</exception>
        public Task<EvaluationReport> ReplayAsync(EvaluationReport report, IJudge? judge, CancellationToken token)
        {
            return ReplayAsync(report, judge, null, token);
        }

        /// <summary>
        /// Re-grade the stored transcripts of a report with the current graders, without calling the model, loading
        /// suites from extra sources too (needed when the run used suites registered in code through
        /// EvaluationRequest.SuiteSources).
        /// </summary>
        /// <param name="report">Report with transcripts retained as all. Not null.</param>
        /// <param name="judge">Judge for rubric checks, or null.</param>
        /// <param name="suiteSources">Extra suite sources, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>A new report with the same trials re-graded.</returns>
        /// <exception cref="ArgumentNullException">Report is null.</exception>
        /// <exception cref="WaffleConfigurationException">The report does not hold every transcript.</exception>
        public async Task<EvaluationReport> ReplayAsync(EvaluationReport report, IJudge? judge, IEnumerable<ISuiteSource>? suiteSources, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(report);
            if (suiteSources != null) suiteSources = Guard.NoNulls(suiteSources, nameof(suiteSources));
            if (!String.Equals(report.Settings.Transcripts, "all", StringComparison.OrdinalIgnoreCase))
                throw new WaffleConfigurationException("Replay needs a report written with --transcripts all; this report kept '" + report.Settings.Transcripts + "' transcripts.");

            EvaluationRequest request = new EvaluationRequest();
            foreach (SuiteInfo s in report.Suites.Where(x => !String.Equals(x.Source, "embedded", StringComparison.Ordinal)))
                if (Directory.Exists(s.Source) && !request.SuiteDirectories.Contains(s.Source)) request.SuiteDirectories.Add(s.Source);
            foreach (string source in report.Suites.SelectMany(s => (s.ChangesSources ?? new List<string>()).Concat(s.PhrasesSources ?? new List<string>())))
                if (Directory.Exists(source) && !request.SuiteDirectories.Contains(source)) request.SuiteDirectories.Add(source);
            if (suiteSources != null) request.SuiteSources.AddRange(suiteSources);
            LoadedSuites loaded = await LoadSuitesAsync(request, token).ConfigureAwait(false);

            MessageLog warnings = new MessageLog();
            // Suites whose phrases are gone. The lists that are left would grade their replies by another rule.
            HashSet<string> ungraded = new HashSet<string>(StringComparer.Ordinal);
            foreach (SuiteInfo s in report.Suites)
            {
                SuiteInfo? now = loaded.Infos.FirstOrDefault(x => x.Id == s.Id);
                bool phrasesGone = now != null && s.PhrasesHash != null && now.PhrasesHash == null;
                if (phrasesGone)
                {
                    MessageLog.Add(warnings, ReportMessages.SuitePhrasesMissing(s.Id));
                    ungraded.Add(s.Id);
                }
                if (now == null) MessageLog.Add(warnings, ReportMessages.SuiteMissing(s.Id));
                else if (s.ChangesHash != null && now.ChangesHash == null)
                {
                    MessageLog.Add(warnings, ReportMessages.SuiteChangesMissing(s.Id));
                    if (now.Version != s.Version) MessageLog.Add(warnings, ReportMessages.SuiteChanged(s.Id, s.Version.ToString(CultureInfo.InvariantCulture), now.Version.ToString(CultureInfo.InvariantCulture)));
                }
                else if (now.Sha256 != s.Sha256 && (!phrasesGone || now.Version != s.Version)) MessageLog.Add(warnings, ReportMessages.SuiteChanged(s.Id, s.Version.ToString(CultureInfo.InvariantCulture), now.Version.ToString(CultureInfo.InvariantCulture)));
            }

            Selection selection = Select(loaded, new List<string> { report.Selection.Requested });
            Dictionary<string, SortedSet<int>> recorded = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
            foreach (CaseResult cr in report.Cases)
            {
                SortedSet<int>? set;
                if (!recorded.TryGetValue(cr.Template, out set)) recorded[cr.Template] = set = new SortedSet<int>();
                // The variant of an own case is its position, not a variant of the generator.
                if (!CaseKeys.IsOwn(CaseKeys.Of(cr.Template, cr.CaseId))) set.Add(cr.Variant);
            }
            List<ResolvedSettingInfo> rows = report.ResolvedSettings ?? new List<ResolvedSettingInfo>();
            List<CaseInstance> cases = Rebuild(loaded, selection, recorded, report.Settings.Seed, r => RecordedInt(rows, RunStepEnum.Behavior, "maxContextTokens", r.Suite.Suite.Dimension, r.Template.SubDimension, r.Template.Id) ?? report.Settings.MaxContextTokens);
            // The originals of tests whose changes are gone would grade replies to other questions.
            HashSet<string> gone = new HashSet<string>(report.Suites.Where(s => s.ChangesHash != null && loaded.Infos.Any(n => n.Id == s.Id && n.ChangesHash == null)).SelectMany(s => s.ChangedTests ?? new List<string>()), StringComparer.Ordinal);
            Dictionary<string, string> suiteOf = loaded.Suites.SelectMany(s => s.Suite.Templates.Select(t => new KeyValuePair<string, string>(t.Id, s.Suite.Id))).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            Dictionary<string, CaseInstance> byId = cases.Where(c => !gone.Contains(c.TemplateId) && !ungraded.Contains(suiteOf[c.TemplateId])).ToDictionary(c => c.CaseId, StringComparer.Ordinal);

            EvaluationReport replay = Clone(report);
            replay.RunId = "wfr_" + _Ids.Generate();
            // Nothing was measured and no task was solved again.
            replay.Performance = null;
            replay.Packs = null;
            replay.Replay = new ReplayInfo { RunId = report.RunId };
            // With other phrases than the run had, the new grades belong to the suite as it is now, not to the one of the run.
            for (int i = 0; i < replay.Suites.Count; i++)
            {
                LoadedSuite? now = loaded.Suites.FirstOrDefault(x => x.Suite.Id == replay.Suites[i].Id);
                if (now == null || now.PhrasesHash == null || now.PhrasesHash == replay.Suites[i].PhrasesHash) continue;
                replay.Suites[i] = now.ToInfo();
                foreach (ReportMessage added in loaded.Messages.Where(m => m.Code == ReportMessageCodes.SuitePhrasesAdded && m.Parameters["suite"] == now.Suite.Id)) MessageLog.Add(warnings, added);
            }
            long asked = judge?.Requests ?? 0;
            object counting = new object();
            // Suites may have changed, so only what the run itself left out counts.
            if (judge != null) replay.Replay.CasesWithoutReply = replay.Cases.Count(x => String.Equals(x.Status, "notApplicable", StringComparison.OrdinalIgnoreCase) && byId.TryGetValue(x.CaseId, out CaseInstance? left) && CaseApplicability.JudgeOnly(left));
            if (replay.Replay.CasesWithoutReply > 0) MessageLog.Add(warnings, ReportMessages.ReplayLeftOut(replay.Replay.CasesWithoutReply));
            MessageLog.Add(warnings, ReportMessages.Replayed(report.RunId));
            // It explains the other sentences, so it comes first.
            replay.Warnings.Add(warnings[^1]);
            replay.Warnings.AddRange(warnings.Take(warnings.Count - 1));
            MessageLog graded = new MessageLog();

            foreach (CaseResult cr in replay.Cases)
            {
                CaseInstance? c;
                if (!byId.TryGetValue(cr.CaseId, out c)) continue;
                JudgePanel panel = new JudgePanel
                {
                    Judge = judge,
                    Votes = RecordedInt(rows, RunStepEnum.Judging, "votes", cr.Dimension, cr.SubDimension, cr.Template) ?? 1,
                    VotePolicy = ResolvedSettingTable.Find(rows, RunStepEnum.Judging, "votePolicy", cr.Dimension, cr.SubDimension, cr.Template)?.Value ?? "majority",
                    AttemptEnded = a =>
                    {
                        lock (counting)
                        {
                            replay.Replay.JudgeInputTokens = Guard.Add(replay.Replay.JudgeInputTokens, a.InputTokens);
                            replay.Replay.JudgeOutputTokens = Guard.Add(replay.Replay.JudgeOutputTokens, a.OutputTokens);
                            replay.Replay.TokensEstimated |= a.TokensEstimated;
                        }
                    }
                };
                // A trial that ran out of time failed for that reason, not for its transcript.
                foreach (TrialResult tr in cr.Trials.Where(t => t.Status == TrialStatusEnum.Graded && !t.TimedOut))
                {
                    TranscriptRecord? rec;
                    if (tr.TranscriptRef == null || !replay.Transcripts.TryGetValue(tr.TranscriptRef, out rec))
                        throw new WaffleConfigurationException("Replay needs every transcript; trial " + tr.Trial + " of " + cr.CaseId + " has none.");
                    tr.Checks = await TrialGrader.GradeWithPanelAsync(c, rec.Transcript, Graders, Checkers, loaded.Phrases, panel, graded, token).ConfigureAwait(false);
                    tr.Score = TrialGrader.Score(tr.Checks);
                }
            }

            replay.Replay.JudgeRequests = (judge?.Requests ?? 0) - asked;
            ScoringInput input = new ScoringInput { Cases = replay.Cases, Instances = byId, Seed = replay.Settings.Seed, JudgeConfigured = judge != null, JudgeKappa = judge?.Info.Kappa };
            input.Settings.BootstrapResamples = replay.Settings.BootstrapResamples;
            input.Settings.CapacityThreshold = replay.Settings.CapacityThreshold;
            ScoringOutput scored = ReportScorer.Score(input);
            replay.Dimensions = scored.Dimensions;
            replay.Overall = scored.Overall;
            replay.Strengths = scored.Strengths;
            replay.Weaknesses = scored.Weaknesses;
            replay.Warnings.AddRange(graded);
            List<ReportMessage> messages = (report.Messages ?? new List<ReportMessage>()).Concat(warnings.Messages).Concat(graded.Messages).Concat(scored.Messages).ToList();
            replay.Messages = MessageLog.For(replay.Strengths.Concat(replay.Weaknesses).Concat(replay.Warnings).Append(replay.IncompleteReason), messages);
            if (judge != null)
            {
                replay.Judge = judge.Info;
                replay.Judges = null;
            }
            AddJudgeWarning(replay);
            return replay;
        }

        /// <summary>
        /// Grade human-labeled verdicts with a judge and report Cohen's kappa.
        /// </summary>
        /// <param name="judge">Judge. Not null.</param>
        /// <param name="labels">Labels written by a person. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Calibration result.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public Task<JudgeCalibrationResult> CalibrateJudgeAsync(IJudge judge, CalibrationLabelFile labels, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(judge);
            ArgumentNullException.ThrowIfNull(labels);
            return JudgeCalibrator.CalibrateAsync(judge, labels, new ScoringSettings().MinJudgeKappa, token);
        }

        /// <summary>
        /// Generate the cases of a selection from loaded suites: for each template that is on, its own cases and then the generated
        /// ones by variant.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="selection">Selection.</param>
        /// <param name="variants">Variants per template. An own case beside the generated ones counts as a variant, and a variant whose
        /// cases are all left out does not.</param>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="maxContextTokens">Context limit passed to generators. Below zero counts as zero.</param>
        /// <returns>Cases in suite and template order.</returns>
        /// <exception cref="SuiteValidationException">A generator failed or produced an invalid case.</exception>
        public List<CaseInstance> GenerateCases(LoadedSuites loaded, Selection selection, int variants, int seed, int maxContextTokens)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(selection);
            maxContextTokens = Guard.AtLeastZero(maxContextTokens);
            List<CaseInstance> cases = new List<CaseInstance>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (TemplateRef r in SelectedTemplates(loaded, selection))
            {
                int left = variants;
                foreach (List<CaseInstance> own in r.Own.Standing().Take(Math.Max(0, variants)))
                {
                    cases.AddRange(Known(own, ids));
                    left--;
                }
                for (int v = 0; left > 0 && !r.Own.CasesOnly; v++)
                {
                    VariantCases made = GenerateVariant(loaded, r, v, seed, maxContextTokens, ids);
                    cases.AddRange(made.Cases);
                    if (!made.LeftOut) left--;
                }
            }
            return cases;
        }

        /// <summary>
        /// Generate cases until each dimension has the target number of distinct cases that count. Variants are
        /// added to one template at a time: first every template gets one, then sub-dimensions below their share
        /// (the larger of MinPerSubDimension and the dimension target divided evenly) grow, then dimensions below
        /// their target. The template with the fewest counted cases in the sub-dimension with the fewest grows next.
        /// A case identical to an earlier case of the same template (same sessions and graders) is skipped, and a
        /// template stops growing after MaxRepeatsInARow variants in a row add nothing new. A template whose first
        /// variant has no counted case (for example rubric only without a judge, or tools when tools are off) is
        /// not grown. Own cases beside the generated ones always run and count. Deterministic for a seed.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="selection">Selection.</param>
        /// <param name="targets">Case targets. Not null.</param>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="maxContextTokens">Context limit passed to generators. Below zero counts as zero.</param>
        /// <param name="counts">Whether a case counts toward the targets (is applicable). Null counts every case.</param>
        /// <returns>Cases and warnings.</returns>
        /// <exception cref="SuiteValidationException">A generator failed or produced an invalid case.</exception>
        public CaseGeneration GenerateCases(LoadedSuites loaded, Selection selection, CaseTargets targets, int seed, int maxContextTokens, Func<CaseInstance, bool>? counts)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(selection);
            ArgumentNullException.ThrowIfNull(targets);
            maxContextTokens = Guard.AtLeastZero(maxContextTokens);
            return Fill(loaded, selection, new GenerationTargets(d => targets.MinPerDimension, d => targets.MinPerSubDimension, t => null, t => targets.MaxVariantsPerTemplate, t => maxContextTokens, targets.MaxRepeatsInARow),
                seed, counts ?? (c => true));
        }

        // Templates with a fixed number of variants keep every case, count toward the targets and never grow.
        private CaseGeneration Fill(LoadedSuites loaded, Selection selection, GenerationTargets targets, int seed, Func<CaseInstance, bool> counted)
        {
            CaseGeneration ret = new CaseGeneration();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            List<TemplateGrowth> all = SelectedTemplates(loaded, selection).Select(r => new TemplateGrowth(r)).ToList();
            foreach (IGrouping<string, TemplateGrowth> dim in all.GroupBy(g => g.Ref.Suite.Suite.Dimension))
            {
                List<TemplateGrowth> templates = dim.ToList();
                foreach (TemplateGrowth g in templates)
                {
                    int? variants = targets.FixedVariants(g.Ref.Template.Id);
                    g.Fixed = variants != null;
                    List<List<CaseInstance>> own = g.Ref.Own.Standing().Take(variants ?? Int32.MaxValue).ToList();
                    foreach (CaseInstance c in own.SelectMany(o => Known(o, ids)))
                    {
                        g.Keys.Add(CaseKey(c));
                        g.Add(c, 0, counted(c));
                    }
                    int left = g.Ref.Own.CasesOnly ? 0 : variants == null ? 1 : variants.Value - own.Count;
                    while (left > 0 && (g.Fixed || !g.Frozen))
                        if (!Grow(loaded, g, seed, ids, counted, targets)) left--;
                    if (g.Fixed || g.Ref.Own.CasesOnly || g.IsUseless) g.Frozen = true;
                }
                List<IGrouping<string, TemplateGrowth>> subs = templates.GroupBy(g => g.Ref.Template.SubDimension).ToList();
                int countable = subs.Count(sg => sg.Any(g => g.Counted > 0));
                int wanted = targets.MinPerDimension(dim.Key);
                foreach (IGrouping<string, TemplateGrowth> sub in subs)
                {
                    List<TemplateGrowth> members = sub.ToList();
                    if (members.All(g => g.Counted == 0)) continue;
                    int least = targets.MinPerSubDimension(sub.Key);
                    int share = Math.Max(least, (wanted + countable - 1) / countable);
                    while (members.Sum(g => g.Counted) < share)
                    {
                        TemplateGrowth? next = members.Where(g => g.CanGrow).OrderBy(g => g.Counted).FirstOrDefault();
                        if (next == null) break;
                        Grow(loaded, next, seed, ids, counted, targets);
                    }
                    int have = members.Sum(g => g.Counted);
                    if (least > 0 && have < least && members.Any(g => !g.Fixed))
                        MessageLog.Add(ret.Warnings, ReportMessages.SubDimensionShort(sub.Key, have, least));
                }
                while (templates.Sum(g => g.Counted) < wanted)
                {
                    TemplateGrowth? next = subs
                        .Where(sg => sg.Any(g => g.CanGrow))
                        .OrderBy(sg => sg.Sum(g => g.Counted))
                        .SelectMany(sg => sg.Where(g => g.CanGrow).OrderBy(g => g.Counted))
                        .FirstOrDefault();
                    if (next == null) break;
                    Grow(loaded, next, seed, ids, counted, targets);
                }
                int total = templates.Sum(g => g.Counted);
                if (templates.All(g => g.Fixed)) continue;
                if (total == 0)
                    MessageLog.Add(ret.Warnings, ReportMessages.DimensionEmpty(dim.Key));
                else if (total < wanted)
                    MessageLog.Add(ret.Warnings, ReportMessages.DimensionShort(dim.Key, total, wanted));
            }
            foreach (TemplateGrowth g in all)
            {
                ret.Cases.AddRange(g.Cases);
                foreach (KeyValuePair<string, double> ms in g.GeneratorMs) ret.GeneratorMs[ms.Key] = ms.Value;
                ret.VariantsPerTemplate[g.Ref.Template.Id] = g.NextVariant;
                if (g.Repeats > 0) ret.RepeatsSkipped[g.Ref.Template.Id] = g.Repeats;
            }
            return ret;
        }

        /// <summary>
        /// Generate the given variants of each template, for example to rebuild the cases of a report. Own cases beside the generated
        /// ones are always included.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="selection">Selection.</param>
        /// <param name="variants">Variant numbers per template id; templates not listed are skipped.</param>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="maxContextTokens">Context limit passed to generators. Below zero counts as zero.</param>
        /// <returns>Cases in suite and template order.</returns>
        /// <exception cref="SuiteValidationException">A generator failed or produced an invalid case.</exception>
        public List<CaseInstance> GenerateCases(LoadedSuites loaded, Selection selection, IReadOnlyDictionary<string, SortedSet<int>> variants, int seed, int maxContextTokens)
        {
            Guard.NoNullValues(variants, nameof(variants));
            maxContextTokens = Guard.AtLeastZero(maxContextTokens);
            return Rebuild(loaded, selection, variants, seed, r => maxContextTokens);
        }

        private List<CaseInstance> Rebuild(LoadedSuites loaded, Selection selection, IReadOnlyDictionary<string, SortedSet<int>> variants, int seed, Func<TemplateRef, int> maxContextTokens)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(selection);
            ArgumentNullException.ThrowIfNull(variants);
            List<CaseInstance> cases = new List<CaseInstance>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (TemplateRef r in SelectedTemplates(loaded, selection))
            {
                SortedSet<int>? wanted;
                if (!variants.TryGetValue(r.Template.Id, out wanted)) continue;
                foreach (List<CaseInstance> own in r.Own.Standing()) cases.AddRange(Known(own, ids));
                if (r.Own.CasesOnly) continue;
                foreach (int v in wanted) cases.AddRange(GenerateVariant(loaded, r, v, seed, maxContextTokens(r), ids).Cases);
            }
            return cases;
        }

        // An option that a generator never asks for is probably misspelled, and the case then uses the default. A generator that
        // reads the options in its own way asks for none, so nothing can be said about it.
        private List<string> UnreadOptions(LoadedSuites loaded, List<TemplateRef> targets)
        {
            List<string> ret = new List<string>();
            foreach (TemplateRef r in targets.Where(r => !String.IsNullOrEmpty(r.Template.Generator) && !r.Own.CasesOnly && r.Template.Options != null && r.Template.Options.Count > 0))
            {
                CaseTemplate t = r.Template;
                HashSet<string> read = new HashSet<string>(StringComparer.Ordinal);
                for (int v = 0; v < 3; v++) Make(loaded, r, v, 1234, Int32.MaxValue, read);
                if (read.Count < 1) continue;
                foreach (string name in t.Options!.Keys.Where(k => !read.Contains(k)))
                {
                    List<string> known = read.OrderBy(k => k, StringComparer.Ordinal).ToList();
                    string? nearest = NearestName.Find(name, known);
                    ret.Add("template '" + t.Id + "': generator '" + t.Generator + "' does not read the option '" + name + "'; " + (nearest != null ? "the nearest one is '" + nearest + "'" : "it reads " + String.Join(", ", known)) + ".");
                }
            }
            return ret;
        }

        // A key that stands for no case is probably a mistake, or a changed option gave the cases other keys.
        private List<string> LostKeys(LoadedSuites loaded, List<TemplateRef> targets)
        {
            List<string> ret = new List<string>();
            foreach (TemplateRef r in targets.Where(r => !r.Own.CasesOnly))
            {
                List<string> keys = r.Own.Replacing.Select(c => c.Replaces!).Concat(r.Template.Without ?? new List<string>()).ToList();
                foreach (IGrouping<int, string> variant in keys.GroupBy(k => CaseKeys.Variant(k) ?? 0).OrderBy(g => g.Key).Take(_LostKeyVariants))
                {
                    HashSet<string> made = new HashSet<string>(Make(loaded, r, variant.Key, 1234, Int32.MaxValue).Select(c => c.CaseId), StringComparer.Ordinal);
                    foreach (string key in variant.Where(k => !made.Contains(CaseKeys.CaseId(r.Template.Id, k)))) ret.Add("template '" + r.Template.Id + "': it makes no case '" + key + "', which replaces or without names.");
                }
            }
            return ret;
        }

        /// <summary>
        /// List the cases of a test in the order in which a run takes them, also those that do not run: own cases that are off,
        /// generated ones that are left out, and the cases of a test that is off. A generated case that equals an earlier one is
        /// skipped, as in a run. Own cases that take the place of a variant above the given number are listed last.
        /// </summary>
        /// <param name="loaded">Loaded suites. Not null.</param>
        /// <param name="templateId">Template id. Not null.</param>
        /// <param name="variants">Variants to generate, 0 to 10000. Fewer when 12 in a row add nothing new.</param>
        /// <param name="seed">Seed. Any value is valid.</param>
        /// <param name="maxContextTokens">Context limit passed to generators. Below zero counts as zero.</param>
        /// <returns>Cases.</returns>
        /// <exception cref="ArgumentNullException">Loaded or the template id is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">Variants is out of range.</exception>
        /// <exception cref="WaffleConfigurationException">No loaded suite has the test.</exception>
        /// <exception cref="SuiteValidationException">The generator failed or produced an invalid case.</exception>
        public List<ListedCase> ListCases(LoadedSuites loaded, string templateId, int variants, int seed, int maxContextTokens)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(templateId);
            if (variants < 0 || variants > 10000) throw new ArgumentOutOfRangeException(nameof(variants), variants, "variants must be between 0 and 10000.");
            maxContextTokens = Guard.AtLeastZero(maxContextTokens);
            TemplateRef r = loaded.Suites.SelectMany(s => s.Suite.Templates.Where(t => t.Id == templateId).Select(t => new TemplateRef(s, t))).FirstOrDefault()
                ?? throw new WaffleConfigurationException("No loaded suite has the test '" + templateId + "'.");
            List<ListedCase> ret = r.Own.Added.Select(c => Listed(r, c)).ToList();
            HashSet<TemplateCase> placed = new HashSet<TemplateCase>();
            HashSet<string> contents = new HashSet<string>(ret.Where(l => l.Enabled).Select(l => CaseKey(l.Case)), StringComparer.Ordinal);
            int repeats = 0;
            for (int v = 0; v < variants && repeats < 12 && !r.Own.CasesOnly; v++)
            {
                int before = ret.Count;
                foreach (CaseInstance c in Make(loaded, r, v, seed, maxContextTokens))
                {
                    string key = CaseKeys.Of(templateId, c.CaseId) ?? c.CaseId;
                    TemplateCase? own = r.Own.At(key);
                    if (own != null)
                    {
                        placed.Add(own);
                        ret.Add(Listed(r, own));
                    }
                    else if (r.Own.IsLeftOut(key)) ret.Add(new ListedCase { Key = key, Case = c, LeftOut = true });
                    else if (contents.Add(CaseKey(c))) ret.Add(new ListedCase { Key = key, Case = c });
                }
                foreach (TemplateCase own in r.Own.Replacing.Where(c => CaseKeys.Variant(c.Replaces) == v && !placed.Contains(c)).ToList())
                {
                    placed.Add(own);
                    ret.Add(Listed(r, own));
                }
                repeats = ret.Count == before ? repeats + 1 : 0;
            }
            ret.AddRange(r.Own.Replacing.Where(c => !placed.Contains(c)).Select(c => Listed(r, c)));
            return ret;
        }

        private static ListedCase Listed(TemplateRef r, TemplateCase own)
        {
            return new ListedCase { Key = CaseKeys.Of(own), OwnId = own.Id, Case = r.Own.Build(own), Enabled = own.IsEnabled };
        }

        private CaseGeneration Generate(LoadedSuites loaded, RunConfiguration config, EvaluationRequest request, int seed)
        {
            Subjects.SubjectCapabilities? caps = request.Subject?.Capabilities;
            GenerationTargets targets = new GenerationTargets(config.MinCases, config.MinCasesPerSubDimension, t => config.For(t).Behavior.Variants,
                t => config.For(t).Behavior.MaxVariantsPerTemplate ?? 500, t => config.For(t).MaxContextTokens, request.Targets.MaxRepeatsInARow);
            return Fill(loaded, config.Selection, targets, seed, c => config.Applicability(c, caps) == null);
        }

        // False when the variant used up its place. True when the template leaves out all of its cases, so that the next one takes it.
        private bool Grow(LoadedSuites loaded, TemplateGrowth g, int seed, HashSet<string> ids, Func<CaseInstance, bool> counted, GenerationTargets targets)
        {
            int v = g.NextVariant++;
            int added = 0;
            long began = System.Diagnostics.Stopwatch.GetTimestamp();
            VariantCases made = GenerateVariant(loaded, g.Ref, v, seed, targets.MaxContextTokens(g.Ref.Template.Id), ids);
            double share = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds / Math.Max(1, made.Cases.Count);
            foreach (CaseInstance c in made.Cases)
            {
                // A changed case runs in its place also when it equals another one.
                if (!g.Fixed && !g.Keys.Add(CaseKey(c)) && c.Origin == CaseOriginEnum.Generated)
                {
                    g.Repeats++;
                    ids.Remove(c.CaseId);
                    continue;
                }
                g.Add(c, share, !c.IsExtra && counted(c));
                added++;
            }
            if (!made.LeftOut) g.RepeatsInARow = added == 0 ? g.RepeatsInARow + 1 : 0;
            if (g.RepeatsInARow >= targets.MaxRepeatsInARow || g.NextVariant >= targets.MaxVariants(g.Ref.Template.Id) || (g.Generated > 0 && g.GeneratedCounted < 1)) g.Frozen = true;
            return made.LeftOut;
        }

        // Adds the ids of own cases, which the loader found to be unique.
        private static List<CaseInstance> Known(List<CaseInstance> own, HashSet<string> ids)
        {
            foreach (CaseInstance c in own) if (!ids.Add(c.CaseId)) throw new SuiteValidationException("Case id '" + c.CaseId + "' is used more than once.");
            return own;
        }

        private static string CaseKey(CaseInstance c)
        {
            return System.Text.Json.JsonSerializer.Serialize(c.Sessions, Serialization.WaffleJsonContext.Default.ListSessionScript)
                + "\n" + System.Text.Json.JsonSerializer.Serialize(c.Graders, Serialization.WaffleJsonContext.Default.ListGraderSpec);
        }

        private static List<TemplateRef> SelectedTemplates(LoadedSuites loaded, Selection selection)
        {
            HashSet<string> wanted = new HashSet<string>(selection.Templates, StringComparer.Ordinal);
            List<TemplateRef> ret = new List<TemplateRef>();
            foreach (LoadedSuite ls in loaded.Suites.OrderBy(s => DimensionCatalog.IndexOf(s.Suite.Dimension)).ThenBy(s => s.Path, StringComparer.Ordinal))
            {
                foreach (CaseTemplate t in ls.Suite.Templates)
                {
                    if (wanted.Contains(t.Id) && t.IsEnabled) ret.Add(new TemplateRef(ls, t));
                }
            }
            return ret;
        }

        private VariantCases GenerateVariant(LoadedSuites loaded, TemplateRef r, int v, int seed, int maxContextTokens, HashSet<string> ids)
        {
            VariantCases ret = r.Own.Overlay(v, Make(loaded, r, v, seed, maxContextTokens));
            foreach (CaseInstance c in ret.Cases) if (!ids.Add(c.CaseId)) throw new SuiteValidationException("Case id '" + c.CaseId + "' is generated more than once.");
            return ret;
        }

        // What the generator makes, whatever the template changes in it.
        private List<CaseInstance> Make(LoadedSuites loaded, TemplateRef r, int v, int seed, int maxContextTokens, HashSet<string>? optionsRead = null)
        {
            LoadedSuite ls = r.Suite;
            CaseTemplate t = r.Template;
            ICaseGenerator generator = String.IsNullOrEmpty(t.Generator) ? _Literal : (Generators.Find(t.Generator) ?? throw new SuiteValidationException("Template '" + t.Id + "' names unknown generator '" + t.Generator + "'."));
            GeneratorContext ctx = new GeneratorContext
            {
                Template = t,
                Dimension = ls.Suite.Dimension,
                Variant = v,
                Seed = seed,
                Random = SeededRandom.From(seed, ls.Suite.Id, t.Id, v.ToString(CultureInfo.InvariantCulture)),
                MaxContextTokens = maxContextTokens,
                Phrases = loaded.Phrases,
                Fixtures = ls.Fixtures,
                SuitePath = ls.Path,
                Corpora = loaded.Corpora
            };
            List<CaseInstance> generated;
            try
            {
                generated = generator.Generate(ctx);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is KeyNotFoundException || ex is IndexOutOfRangeException || ex is JsonException || ex is ArithmeticException || ex is TimeoutException || ex is WaffleConfigurationException)
            {
                throw new SuiteValidationException("Generator '" + (t.Generator ?? "literal") + "' failed for template '" + t.Id + "' variant " + v + ": " + ex.Message, ex);
            }
            optionsRead?.UnionWith(ctx.OptionsRead);
            foreach (CaseInstance c in generated)
            {
                if (String.IsNullOrEmpty(c.Dimension)) c.Dimension = ls.Suite.Dimension;
                if (String.IsNullOrEmpty(c.SubDimension)) c.SubDimension = t.SubDimension;
                if (String.IsNullOrEmpty(c.TemplateId)) c.TemplateId = t.Id;
                if (c.Sessions.Count < 1 || c.Sessions.Any(s => s.Turns.Count < 1)) throw new SuiteValidationException("Case '" + c.CaseId + "' has no sessions or a session with no turns.");
                if (c.Sessions.Any(s => s.Turns[^1].Given != null)) throw new SuiteValidationException("Case '" + c.CaseId + "' ends with a given reply.");
                if (c.Graders.Count < 1) throw new SuiteValidationException("Case '" + c.CaseId + "' has no graders.");
            }
            return generated;
        }

        /// <summary>
        /// Parse a dimension selection against loaded suites.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="items">Selection items.</param>
        /// <returns>Selection.</returns>
        /// <exception cref="WaffleConfigurationException">Unknown or empty selection, or an item names a test that is off.</exception>
        public static Selection Select(LoadedSuites loaded, IEnumerable<string?> items)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            Dictionary<string, string> dims = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> subs = new Dictionary<string, string>(StringComparer.Ordinal);
            List<string> templates = new List<string>();
            HashSet<string> off = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> offSubs = new HashSet<string>(StringComparer.Ordinal);
            foreach (LoadedSuite ls in loaded.Suites.OrderBy(s => DimensionCatalog.IndexOf(s.Suite.Dimension)).ThenBy(s => s.Path, StringComparer.Ordinal))
            {
                foreach (CaseTemplate t in ls.Suite.Templates)
                {
                    if (!t.IsEnabled)
                    {
                        off.Add(t.Id);
                        offSubs.Add(t.SubDimension);
                        continue;
                    }
                    templates.Add(t.Id);
                    dims[t.Id] = ls.Suite.Dimension;
                    subs[t.Id] = t.SubDimension;
                }
            }
            return SelectionParser.Parse(items, templates, dims, subs, name => off.Contains(name) || (offSubs.Contains(name) && !subs.ContainsValue(name)));
        }

        #endregion

        #region Private-Methods

        private static async Task<IDisposable?> LeaseAsync(RunThrottle throttle, RunRecorder recorded, int trials, CancellationToken token)
        {
            if (trials < 1) return null;
            long asked = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                return await throttle.RunLeaseAsync(token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The trials see the same token, so none of them runs and the report says why.
                return null;
            }
            finally
            {
                if (throttle.HoldsLease) recorded.Trials.Waited(System.Diagnostics.Stopwatch.GetElapsedTime(asked).TotalMilliseconds);
            }
        }

        private async Task RunOneAsync(TrialContext context, TelemetryScope<CaseTelemetry> caseScope, CaseInstance testCase, int trial, TemplateSettings template, TrialRunSettings settings, CancellationToken token)
        {
            EvaluationRequest request = context.Request;
            RunState state = context.State;
            TrialResult result = new TrialResult { Trial = trial, Status = TrialStatusEnum.NotRun };
            TrialOutcome outcome = new TrialOutcome();
            settings = settings.WithContext(new RequestContext { RunId = context.RunId, CaseKey = RequestContext.KeyOf(context.RunId, testCase.CaseId), Trial = trial, Labels = request.Labels });
            TrialMeasurement m = new TrialMeasurement { RunId = context.RunId, CaseId = testCase.CaseId, Template = testCase.TemplateId, Dimension = testCase.Dimension, SubDimension = testCase.SubDimension, Trial = trial, Result = result };
            List<AttemptMeasurement> judging = new List<AttemptMeasurement>();
            JudgeMeter judged = new JudgeMeter();
            List<SemaphoreSlim> held = new List<SemaphoreSlim>();
            bool sent = false;
            string? skipped = null;
            using TelemetryScope<TrialTelemetry> recorded = caseScope.Begin(new TrialTelemetry { Trial = trial });
            try
            {
                long queued = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    held = await context.Throttle.EnterAsync(template, context.Gateway.Stopping).ConfigureAwait(false);
                }
                finally
                {
                    context.Dequeued();
                    m.PlaceWaitMs = System.Diagnostics.Stopwatch.GetElapsedTime(queued).TotalMilliseconds;
                    recorded.AddStage(TelemetryStageEnum.Queued, m.PlaceWaitMs);
                    context.Telemetry.Trials.Waited(m.PlaceWaitMs);
                    context.Telemetry.Trials.Enter();
                }
                m.StartedUtc = DateTime.UtcNow;
                if (token.IsCancellationRequested || context.Gateway.Budget.Exceeded) return;
                bool usesTools = settings.ToolsEnabled && testCase.Sessions.Any(x => x.Tools != null);
                string? toolsReason = state.ToolsUnsupportedReason;
                if (usesTools && toolsReason != null)
                {
                    skipped = toolsReason;
                    state.MarkNotApplicable(testCase, toolsReason);
                    return;
                }
                sent = true;
                state.Started();
                Report(context.Progress, state.Snapshot(EvaluationPhaseEnum.Running, context.Gateway.Budget, null));
                Raise(Events.TrialStarted, new TrialEvent { CaseId = testCase.CaseId, Dimension = testCase.Dimension, Trial = trial });
                outcome.Counters.Retrying = e =>
                {
                    e.CaseId = testCase.CaseId;
                    e.Dimension = testCase.Dimension;
                    e.Trial = trial;
                    Report(context.Progress, state.Snapshot(EvaluationPhaseEnum.Running, context.Gateway.Budget, e.Message));
                    Raise(Events.Retry, e);
                };
                outcome.Counters.AttemptEnded = a => context.Recorder.AttemptAsync(testCase.CaseId, trial, a);
                await ConverseAsync(context, testCase, template, settings, outcome, result, token).ConfigureAwait(false);
                m.SubjectMs = outcome.DurationMs;
                if (outcome.ToolsUnsupported && usesTools)
                {
                    state.ToolsUnsupportedReason = "needs tool calling, which this model does not support (" + outcome.Error + "); run with --tools off to skip tool cases without sending them";
                    await context.Recorder.NoteAsync(RunJournalEntryKindEnum.ToolsUnsupported, state.ToolsUnsupportedReason).ConfigureAwait(false);
                    skipped = state.ToolsUnsupportedReason;
                    state.MarkNotApplicable(testCase, state.ToolsUnsupportedReason!);
                    return;
                }
                int stopAfter = context.Configuration.Behavior.StopAfterIdenticalErrors ?? 5;
                if (outcome.PromptCut != null)
                {
                    result.PromptCut = true;
                    result.Checks = TrialGrader.Ungraded(testCase, outcome.PromptCut);
                    result.Status = TrialStatusEnum.NotApplicable;
                    state.RecordForEarlyStop(null, stopAfter);
                    Raise(Events.TrialGraded, new TrialEvent { CaseId = testCase.CaseId, Dimension = testCase.Dimension, Trial = trial, Result = result });
                }
                else if (outcome.Error != null)
                {
                    result.Status = TrialStatusEnum.Error;
                    result.Score = 0;
                    result.Error = outcome.Error;
                    if (state.RecordForEarlyStop(outcome.Error, stopAfter)) state.OnStop?.Invoke();
                    Raise(Events.Error, new TrialEvent { CaseId = testCase.CaseId, Dimension = testCase.Dimension, Trial = trial, Result = result, Message = outcome.Error, Error = outcome.Error, Failure = result.TimedOut ? Subjects.SubjectFailureEnum.Timeout : outcome.Counters.Attempts.LastOrDefault()?.Failure });
                }
                else
                {
                    if (result.TimedOut)
                    {
                        result.Checks = TrialGrader.FailAll(testCase, TimeoutText(template));
                    }
                    else
                    {
                        long grading = System.Diagnostics.Stopwatch.GetTimestamp();
                        try
                        {
                            JudgePanel panel = context.Throttle.Panel(template);
                            panel.AttemptEnded = a =>
                            {
                                judging.Add(a);
                                judged.Add(a);
                                state.Judge.Add(a);
                            };
                            panel.Origin = settings.Context;
                            panel.Meter = context.Telemetry.Votes;
                            if (context.Gateway.Budget.CountsJudge) panel.Allowances = () => new JudgeAllowance(context.Gateway.Budget, () => context.Gateway.OnBudgetExceeded?.Invoke());
                            result.Checks = await TrialGrader.GradeWithPanelAsync(testCase, outcome.Transcript, Graders, Checkers, context.Phrases, panel, context.Warnings, token).ConfigureAwait(false);
                        }
                        finally
                        {
                            m.GradingMs = System.Diagnostics.Stopwatch.GetElapsedTime(grading).TotalMilliseconds;
                            recorded.AddStage(TelemetryStageEnum.Grading, m.GradingMs);
                        }
                    }
                    result.Score = TrialGrader.Score(result.Checks);
                    result.Status = TrialStatusEnum.Graded;
                    state.RecordForEarlyStop(null, stopAfter);
                    Raise(Events.TrialGraded, new TrialEvent { CaseId = testCase.CaseId, Dimension = testCase.Dimension, Trial = trial, Result = result });
                }
            }
            catch (OperationCanceledException)
            {
                // Also a JudgeLimitException: an answer without a verdict is no result, and the trial runs again on resume.
                result.Status = TrialStatusEnum.NotRun;
            }
            finally
            {
                string? message = null;
                if (result.Status == TrialStatusEnum.Error) message = testCase.CaseId + " trial " + trial + ": error: " + result.Error;
                else if (result.PromptCut) message = testCase.CaseId + " trial " + trial + ": not graded: " + outcome.PromptCut;
                else if (result.Status == TrialStatusEnum.Graded)
                {
                    CheckResult? failed = result.Checks.FirstOrDefault(c => c.Required && c.Status == CheckStatusEnum.Failed);
                    if (failed != null) message = testCase.CaseId + " trial " + trial + ": failed " + failed.Id;
                }
                bool finished = result.Status != TrialStatusEnum.NotRun;
                context.Telemetry.Trials.Leave();
                context.Telemetry.Trials.Done(TrialRecorder.End(recorded, result, skipped, template, outcome.Transcript));
                if (finished)
                    await context.Recorder.TrialAsync(testCase.CaseId, result, RunState.Retain(result, outcome.Transcript, request.Transcripts) ? outcome.Transcript : null, judged).ConfigureAwait(false);
                else if (judged.Requests > 0)
                    await context.Recorder.JudgedAsync(testCase.CaseId, trial, judged).ConfigureAwait(false);
                state.Complete(testCase, result, sent ? outcome.Transcript : null, request.Transcripts);
                if (sent) state.Ended();
                if (sent && Events.TrialMeasured != null)
                {
                    m.TimedOut = result.TimedOut;
                    m.Transcript = outcome.Transcript;
                    m.Attempts.AddRange(outcome.Counters.Attempts);
                    m.Attempts.AddRange(judging);
                    try
                    {
                        Events.TrialMeasured(m);
                    }
                    catch (Exception)
                    {
                        // Handler exceptions are ignored by contract.
                    }
                }
                Report(context.Progress, state.Snapshot(EvaluationPhaseEnum.Running, context.Gateway.Budget, message));
                if (finished) await PauseAsync(context, template, token).ConfigureAwait(false);
                RunThrottle.Leave(held);
            }
        }

        private static async Task ConverseAsync(TrialContext context, CaseInstance testCase, TemplateSettings template, TrialRunSettings settings, TrialOutcome outcome, TrialResult result, CancellationToken token)
        {
            using (TrialClock clock = new TrialClock(template.Behavior.TrialTimeoutSeconds))
            using (CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(token, clock.Token))
            {
                outcome.Counters.Clock = clock;
                try
                {
                    await TrialRunner.RunAsync(testCase, context.Gateway, settings, outcome, linked.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (clock.Expired && !token.IsCancellationRequested)
                {
                    result.TimedOut = true;
                    if (template.Behavior.OnTrialTimeout != "fail") outcome.Error = TimeoutText(template);
                }
                finally
                {
                    outcome.Counters.Clock = null;
                    result.DurationMs = outcome.DurationMs;
                    result.Requests = outcome.Counters.Requests;
                    result.Retries = outcome.Counters.Retries;
                    result.Truncated = outcome.Counters.Attempts.Any(a => CutReplies.Is(a.FinishReason));
                    result.Usage = new TokenUsage { InputTokens = outcome.Counters.InputTokens, OutputTokens = outcome.Counters.OutputTokens };
                }
            }
        }

        private static async Task PauseAsync(TrialContext context, TemplateSettings template, CancellationToken token)
        {
            int pause = template.Behavior.PauseBetweenTrialsMs ?? 0;
            if (pause < 1 || context.Waiting < 1) return;
            try
            {
                context.Telemetry.Paused(pause);
                await Task.Delay(pause, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // The run is stopping; the trial itself has finished.
            }
        }

        private static string TimeoutText(TemplateSettings template)
        {
            return "the trial reached its time limit of " + (template.Behavior.TrialTimeoutSeconds ?? 0).ToString(CultureInfo.InvariantCulture) + " seconds";
        }

        private static CancellationTokenSource Limit(int? seconds, TimeSpan used)
        {
            if (seconds == null) return new CancellationTokenSource();
            TimeSpan left = TimeSpan.FromSeconds(seconds.Value) - used;
            return new CancellationTokenSource(left > TimeSpan.FromMilliseconds(1) ? left : TimeSpan.FromMilliseconds(1));
        }

        private static async Task BeginJournalAsync(JournalRecorder recorder, JournalHistory? history, EvaluationRequest request, RunConfiguration config, ISubject subject, LoadedSuites loaded, List<CaseInstance> cases,
            RunState state, int seed, DateTime started, string runId, CancellationToken token)
        {
            EvaluationReport head = BuildHead(request, config, subject, loaded, cases, seed, started, runId, null, state.ContextWindow);
            RunJournalPlan plan = new RunJournalPlan
            {
                RunId = runId,
                WaffleVersion = head.Tool.Version,
                StartedUtc = started,
                Seed = seed,
                ConfigurationHash = head.ConfigurationHash,
                Configuration = ConfigurationHash.ResumeLines(head),
                Suites = head.Suites,
                Trials = state.Remaining,
                ContextWindow = state.ContextWindow
            };
            if (history == null)
            {
                await recorder.BeginAsync(plan, token).ConfigureAwait(false);
                return;
            }
            List<string> differences = history.Differences(plan);
            if (differences.Count > 0)
                throw new WaffleConfigurationException("Run " + runId + " cannot be resumed with this request: " + String.Join("; ", differences) + ".");
            await recorder.ResumedAsync(request.RetryErroredTrials ? history.RepeatErrors() : 0).ConfigureAwait(false);
        }

        private static void Restore(JournalHistory history, EvaluationRequest request, List<CaseInstance> cases, RunState state, RequestGateway gateway)
        {
            if (history.ToolsUnsupportedReason != null) state.ToolsUnsupportedReason = history.ToolsUnsupportedReason;
            foreach (CaseInstance c in cases)
                foreach (TrialResult t in state.TrialsOf(c.CaseId))
                {
                    RunJournalEntry? entry;
                    if (!history.Finished.TryGetValue(JournalHistory.Key(c.CaseId, t.Trial), out entry)) continue;
                    entry.Result!.TranscriptRef = null;
                    state.Complete(c, entry.Result, entry.Transcript, request.Transcripts);
                    // Errors from before do not count toward stopping early: resuming is a new attempt.
                    if (entry.Result.Status == TrialStatusEnum.Graded) state.RecordForEarlyStop(null, 0);
                }
            if (history.ServedModel != null) gateway.NoteServedModel(history.ServedModel);
            if (history.TokensEstimated) gateway.NoteEstimated();
            gateway.NoteAnswers(history.Answers, history.EmptyAnswers);
            gateway.Budget.AddRetries(history.Finished.Values.Sum(e => (long)e.Result!.Retries) + history.RepeatedRetries);
            bool spent = gateway.Budget.AddJudge(Math.Max(history.JudgeRequests, state.Judge.Requests), state.Judge.InputTokens ?? 0, state.Judge.OutputTokens ?? 0, state.Judge.KnownCostUsd);
            if (gateway.Budget.Restore(history.InputTokens, history.OutputTokens, history.Requests) || spent) gateway.OnBudgetExceeded?.Invoke();
        }

        // Only for a run that IncompleteReason found incomplete: none of the reasons it checks first applies.
        private static bool EndedByErrors(RunState state, CancellationToken token)
        {
            return !token.IsCancellationRequested && !((state.RunTimedOut || state.StepTimedOut) && state.Remaining > 0) && !state.BudgetExceeded;
        }

        private static ReportMessage? IncompleteReason(RunConfiguration config, RunState state, RunBudget budget, CancellationToken token)
        {
            if (token.IsCancellationRequested) return ReportMessages.Canceled();
            if (state.RunTimedOut && state.Remaining > 0) return ReportMessages.RunTimeLimit(config.Behavior.RunTimeoutSeconds ?? 0, state.Remaining);
            if (state.StepTimedOut && state.Remaining > 0) return ReportMessages.StepTimeLimit(config.Behavior.StepTimeoutSeconds ?? 0, state.Remaining);
            if (state.BudgetExceeded) return ReportMessages.BudgetReached(budget.Describe(), budget.DescribeValues());
            if (state.Stopped != null) return state.Stopped;
            int errors = state.Errors;
            int ran = state.Graded + errors;
            double rate = ran == 0 ? 0 : (double)errors / ran;
            double allowed = config.Behavior.MaxErrorRate ?? 0.05;
            return rate <= allowed ? null : ReportMessages.ErrorRate(errors, ran, rate, allowed);
        }

        private static void Warn(EvaluationReport report, ReportMessage message)
        {
            report.Warnings.Add(message.Text);
            (report.Messages ??= new List<ReportMessage>()).Add(message);
        }

        private static int? RecordedInt(List<ResolvedSettingInfo> rows, RunStepEnum step, string setting, string dimension, string subDimension, string template)
        {
            int value;
            ResolvedSettingInfo? row = ResolvedSettingTable.Find(rows, step, setting, dimension, subDimension, template);
            return row != null && Int32.TryParse(row.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) ? value : null;
        }

        /// <summary>
        /// Add a run-level warning when the judge failed on judged checks, so a judge problem is never silent.
        /// </summary>
        /// <param name="report">Report. Not null.</param>
        public static void AddJudgeWarning(EvaluationReport report)
        {
            ArgumentNullException.ThrowIfNull(report);
            List<CheckResult> judged = report.Cases.SelectMany(c => c.Trials).SelectMany(t => t.Checks).Where(k => String.Equals(k.GradedBy, "rubric", StringComparison.Ordinal)).ToList();
            List<CheckResult> failed = judged.Where(k => k.Status == CheckStatusEnum.NotGraded && (k.Evidence ?? "").StartsWith("judge error", StringComparison.Ordinal)).ToList();
            if (failed.Count == 0) return;
            Warn(report, ReportMessages.JudgeFailed(failed.Count, judged.Count, failed[0].Evidence));
        }

        private static EvaluationReport BuildHead(EvaluationRequest request, RunConfiguration config, ISubject subject, LoadedSuites loaded, List<CaseInstance> cases, int seed, DateTime started, string runId, string? servedModel, ContextWindowFinding? window)
        {
            EvaluationReport report = new EvaluationReport();
            report.Tool = EnvironmentCapture.Tool();
            report.RunId = runId;
            report.StartedUtc = started;

            SubjectInfo info = subject.Info;
            ToolModeEnum toolMode = SettingText.ToolMode(config.Behavior.ToolMode);
            report.Subject = new ReportSubject
            {
                Access = info.Access.ToString().ToLowerInvariant(),
                Provider = info.Provider,
                Endpoint = info.Endpoint == null ? null : (request.RedactEndpoint ? ReportRedactor.RedactEndpoint(info.Endpoint) : info.Endpoint),
                Model = info.Model,
                ServedModel = servedModel ?? info.ServedModel,
                Auth = info.Auth,
                Tools = toolMode == ToolModeEnum.Off ? "off" : info.Tools,
                Harness = info.Harness,
                HarnessVersion = info.HarnessVersion,
                Command = info.Command,
                Sampling = SettingText.Sampling(config.Behavior)
            };
            if (info.Access == AccessKindEnum.Harness) report.Subject.Notes.Add("A harness result measures the model and the harness together. Do not pool results across harness versions.");
            if (toolMode == ToolModeEnum.Auto) report.Subject.Notes.Add("Tool mode auto resolved to " + report.Subject.Tools + ".");
            IJudge? main = config.Judge ?? config.Judges.FirstOrDefault();
            if (main != null) report.Judge = JudgeInfo(main, config.NamedJudges.FirstOrDefault(n => ReferenceEquals(n.Value, main)).Key, request.RedactEndpoint);
            if (config.NamedJudges.Count > 0)
                report.Judges = config.Judges.Select(j => JudgeInfo(j, config.NamedJudges.FirstOrDefault(n => ReferenceEquals(n.Value, j)).Key, request.RedactEndpoint)).ToList();

            Selection selection = config.Selection;
            RunSettings b = config.Behavior;
            report.Selection = new SelectionInfo { Requested = selection.Requested, Dimensions = selection.Dimensions, SubDimensions = selection.SubDimensions };
            report.Settings = new SettingsInfo
            {
                Variants = b.Variants ?? 0,
                MinCasesPerDimension = b.Variants == null ? b.MinCases : null,
                MinCasesPerSubDimension = b.Variants == null ? b.MinCasesPerSubDimension : null,
                Trials = b.Trials ?? 3,
                Seed = seed,
                BootstrapResamples = request.Scoring.BootstrapResamples,
                MaxErrorRate = b.MaxErrorRate ?? 0.05,
                MaxContextTokens = b.MaxContextTokens ?? 32768,
                MaxToolIterations = b.MaxToolIterations ?? 12,
                Concurrency = b.Concurrency ?? 4,
                CapacityThreshold = request.Scoring.CapacityThreshold,
                Transcripts = request.Transcripts.ToString().ToLowerInvariant(),
                Label = request.Label,
                Streaming = b.Streaming ?? "off",
                ContextWindow = window
            };
            report.Profile = request.Profile;
            report.ResolvedSettings = config.Rows;
            report.Labels = request.Labels.Count > 0 ? new Dictionary<string, string>(request.Labels, StringComparer.Ordinal) : null;
            HashSet<string> usedSuites = new HashSet<string>(cases.Select(c => c.Dimension), StringComparer.Ordinal);
            report.Suites = loaded.Suites.Where(s => usedSuites.Contains(s.Suite.Dimension)).Select(s => s.ToInfo()).ToList();
            report.ConfigurationHash = ConfigurationHash.Compute(report);
            return report;
        }

        // The window that decides which cases fit, or null when the subject cannot tell. Nothing that goes wrong here may stop a run.
        private static async Task<ContextWindowFinding?> WindowAsync(ISubject? subject, bool load, CancellationToken token)
        {
            if (!(subject is IContextWindowSource source) || token.IsCancellationRequested) return null;
            try
            {
                ContextWindowReport? told = load ? await source.LoadContextWindowAsync(token).ConfigureAwait(false) : await source.DiscoverContextWindowAsync(token).ConfigureAwait(false);
                return told?.Limit();
            }
            catch (Exception)
            {
                // Without a window every case is sent, and the count of tokens that the endpoint reports still shows a cut prompt.
                return null;
            }
        }

        // Asked after the trials, when the model is loaded and its context window is known.
        private static async Task DescribeModelAsync(ReportSubject to, ISubject subject, CancellationToken token)
        {
            if (!(subject is IModelDescriber describer) || token.IsCancellationRequested) return;
            try
            {
                ModelDescription? told = await describer.DescribeModelAsync(token).ConfigureAwait(false);
                to.Quantization = told?.Quantization;
                to.ParameterSize = told?.ParameterSize;
                to.ContextTokens = told?.ContextTokens;
            }
            catch (Exception)
            {
                // Whatever goes wrong here, the results are worth more than the description.
            }
        }

        private static ReportJudge JudgeInfo(IJudge judge, string? name, bool redact)
        {
            ReportJudge ret = judge.Info.Copy();
            ret.Name = name;
            if (redact && ret.Endpoint != null) ret.Endpoint = ReportRedactor.RedactEndpoint(ret.Endpoint);
            return ret;
        }

        private static EvaluationReport BuildReport(EvaluationRequest request, RunConfiguration config, ISubject subject, LoadedSuites loaded, List<CaseInstance> cases, RunState state,
            int seed, DateTime started, string runId, RequestGateway gateway, MessageLog warnings)
        {
            EvaluationReport report = BuildHead(request, config, subject, loaded, cases, seed, started, runId, gateway.ServedModel, state.ContextWindow);

            report.Provenance = EnvironmentCapture.Capture();
            // Who hides the endpoint wants to share the report, and the name of a computer says who made it.
            if (request.RedactEndpoint) report.Provenance.Machine = "";
            report.Provenance.CommandLine = request.CommandLine;
            foreach (string dir in request.SuiteDirectories) report.Provenance.SuiteDirectories.Add(dir + " @ " + GitInfo.Capture(dir).ToString());

            int refCounter = 0;
            int cutCases = 0;
            foreach (CaseInstance c in cases)
            {
                CaseResult cr = new CaseResult
                {
                    CaseId = c.CaseId,
                    Name = c.Name,
                    Template = c.TemplateId,
                    Dimension = c.Dimension,
                    SubDimension = c.SubDimension,
                    Kind = c.Kind.ToString().ToLowerInvariant(),
                    Variant = c.Variant,
                    ParaphraseIndex = c.ParaphraseIndex,
                    Parameters = c.Parameters
                };
                string? reason = state.NotApplicable[c.CaseId];
                if (reason != null)
                {
                    cr.Status = "notApplicable";
                    cr.Reason = reason;
                    cr.PromptTooLong = state.TooLong.Contains(c.CaseId);
                }
                else
                {
                    List<TrialResult> trials = state.TrialsOf(c.CaseId);
                    cr.Trials = trials;
                    if (trials.All(t => t.Status == TrialStatusEnum.NotRun))
                    {
                        cr.Status = "notRun";
                        cr.Reason = "the run stopped before this case ran";
                    }
                    TrialResult? cut = trials.FirstOrDefault(t => t.PromptCut);
                    if (cut != null)
                    {
                        // The trials that did get the whole prompt are kept, but a score from only those would be another test.
                        cr.Status = "notApplicable";
                        cr.Reason = cut.Checks.FirstOrDefault()?.Evidence ?? "the endpoint cut the prompt";
                        cr.PromptTooLong = true;
                        cutCases++;
                    }
                    foreach (TrialResult t in trials)
                    {
                        TrialTranscript? tt = state.TranscriptOf(c.CaseId, t.Trial);
                        if (tt == null) continue;
                        refCounter++;
                        string key = "t-" + refCounter.ToString("D6", CultureInfo.InvariantCulture);
                        t.TranscriptRef = key;
                        report.Transcripts[key] = new TranscriptRecord { CaseId = c.CaseId, Trial = t.Trial, Transcript = tt };
                    }
                }
                report.Cases.Add(cr);
            }

            ScoringInput input = new ScoringInput
            {
                Cases = report.Cases,
                Instances = cases.ToDictionary(c => c.CaseId, StringComparer.Ordinal),
                Settings = request.Scoring,
                Seed = seed,
                JudgeConfigured = config.JudgeConfigured,
                JudgeKappa = config.JudgeKappa
            };
            ScoringOutput scored = ReportScorer.Score(input);
            report.Dimensions = scored.Dimensions;
            report.Overall = scored.Overall;
            report.Strengths = scored.Strengths;
            report.Weaknesses = scored.Weaknesses;

            report.Usage = new UsageSummary
            {
                InputTokens = gateway.Budget.InputTokens,
                OutputTokens = gateway.Budget.OutputTokens,
                Requests = report.Cases.SelectMany(c => c.Trials).Sum(t => (long)t.Requests),
                Retries = report.Cases.SelectMany(c => c.Trials).Sum(t => (long)t.Retries),
                JudgeRequests = config.Judges.Sum(j => j.Requests),
                EstimatedCostUsd = gateway.Budget.CostUsd,
                TokensEstimated = gateway.TokensEstimated
            };
            if (cutCases > 0) Warn(report, ReportMessages.PromptsCut(cutCases));
            if (gateway.TokensEstimated) Warn(report, ReportMessages.TokensEstimated());
            if (gateway.EmptyAnswers > gateway.Answers / 2) Warn(report, ReportMessages.EmptyAnswers(gateway.EmptyAnswers, gateway.Answers));
            lock (warnings)
            {
                report.Warnings.AddRange(warnings.Distinct().Take(200));
                report.Messages = MessageLog.For(report.Strengths.Concat(report.Weaknesses).Concat(report.Warnings), scored.Messages.Concat(report.Messages ?? new List<ReportMessage>()).Concat(warnings.Messages));
            }
            return report;
        }

        private static void Validate(EvaluationRequest request, bool requireSubject)
        {
            if (requireSubject && request.Subject == null) throw new WaffleConfigurationException("EvaluationRequest.Subject is required.");
            if (request.Dimensions == null || request.Dimensions.Count < 1) throw new WaffleConfigurationException("EvaluationRequest.Dimensions is empty.");
            if (request.Variants != null) Range(request.Variants.Value, 1, 50, "Variants");
            if (request.Targets == null) throw new WaffleConfigurationException("EvaluationRequest.Targets is required.");
            Range(request.Targets.MinPerDimension, 1, 5000, "Targets.MinPerDimension");
            Range(request.Targets.MinPerSubDimension, 0, 1000, "Targets.MinPerSubDimension");
            Range(request.Targets.MaxVariantsPerTemplate, 1, 10000, "Targets.MaxVariantsPerTemplate");
            Range(request.Targets.MaxRepeatsInARow, 1, 1000, "Targets.MaxRepeatsInARow");
            Range(request.Trials, 1, 50, "Trials");
            Range(request.Concurrency, 1, 64, "Concurrency");
            Range(request.MaxRetries, 0, 20, "MaxRetries");
            Range(request.RetryBaseDelayMs, 0, 60000, "RetryBaseDelayMs");
            Range(request.MaxToolIterations, 1, 100, "MaxToolIterations");
            Range(request.MaxContextTokens, 1024, 2000000, "MaxContextTokens");
            Range(request.StopAfterIdenticalErrors, 0, 1000, "StopAfterIdenticalErrors");
            if (request.MaxErrorRate < 0 || request.MaxErrorRate > 1) throw new WaffleConfigurationException("MaxErrorRate must be between 0 and 1 (was " + request.MaxErrorRate.ToString(CultureInfo.InvariantCulture) + ").");
            if (request.RequestsPerMinute != null) Range(request.RequestsPerMinute.Value, 1, 100000, "RequestsPerMinute");
            if (request.MaxTokensTotal != null && request.MaxTokensTotal.Value < 1) throw new WaffleConfigurationException("MaxTokensTotal must be at least 1.");
            if (request.MaxCostUsd != null && request.Pricing.InputPerMillionTokens == null && request.Pricing.OutputPerMillionTokens == null)
                throw new WaffleConfigurationException("MaxCostUsd needs prices (PricingSettings) to estimate cost.");
            if (request.Scoring.BootstrapResamples < 100) throw new WaffleConfigurationException("BootstrapResamples must be at least 100.");
            if (request.Sampling.Temperature != null && (request.Sampling.Temperature < 0 || request.Sampling.Temperature > 2)) throw new WaffleConfigurationException("Temperature must be between 0 and 2.");
            if (request.Sampling.TopP != null && (request.Sampling.TopP < 0 || request.Sampling.TopP > 1)) throw new WaffleConfigurationException("TopP must be between 0 and 1.");
            if (request.Sampling.MaxTokens != null && request.Sampling.MaxTokens < 1) throw new WaffleConfigurationException("MaxTokens must be at least 1.");
        }

        private static void Range(int value, int min, int max, string name)
        {
            if (value < min || value > max)
                throw new WaffleConfigurationException(name + " must be between " + min.ToString(CultureInfo.InvariantCulture) + " and " + max.ToString(CultureInfo.InvariantCulture) + " (was " + value.ToString(CultureInfo.InvariantCulture) + ").");
        }

        private static int DrawSeed(RunConfiguration config)
        {
            // Models can only be ranked on the same cases.
            if (config.Selection.Requested == DimensionCatalog.RankingSelection) return DimensionCatalog.RankingSeed;
            return System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, Int32.MaxValue);
        }

        private static void Report(IProgress<EvaluationProgress>? progress, EvaluationProgress snapshot)
        {
            if (progress == null) return;
            try
            {
                progress.Report(snapshot);
            }
            catch (InvalidOperationException)
            {
            }
        }

        private static void Raise(Action<TrialEvent>? handler, TrialEvent e)
        {
            if (handler == null) return;
            try
            {
                handler(e);
            }
            catch (Exception)
            {
                // Handler exceptions are ignored by contract.
            }
        }

        private static EvaluationReport Clone(EvaluationReport report)
        {
            return JsonReportWriter.Deserialize(JsonReportWriter.Serialize(report));
        }

        #endregion
    }
}

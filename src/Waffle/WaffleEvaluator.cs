namespace Waffle
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using PrettyId;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Comparison;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Generators;
    using Waffle.Graders;
    using Waffle.Hashing;
    using Waffle.Judging;
    using Waffle.Provenance;
    using Waffle.Reporting;
    using Waffle.Scoring;
    using Waffle.Subjects;
    using Waffle.Suites;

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
            GeneratorSetAgent.RegisterAll(Generators);
            GeneratorSetAgent.RegisterCheckers(Checkers);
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
        public async Task<EvaluationReport> RunAsync(EvaluationRequest request, IProgress<EvaluationProgress>? progress, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(request);
            Validate(request, true);
            ISubject subject = request.Subject!;
            DateTime started = DateTime.UtcNow;
            System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
            int seed = request.Seed ?? DrawSeed();

            Report(progress, new EvaluationProgress { Phase = EvaluationPhaseEnum.Planning });
            LoadedSuites loaded = await LoadSuitesAsync(request, token).ConfigureAwait(false);
            Selection selection = Select(loaded, request.Dimensions);
            CaseGeneration generation = Generate(loaded, selection, request, seed);
            List<CaseInstance> cases = generation.Cases;

            Dictionary<string, string?> notApplicable = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (CaseInstance c in cases)
                notApplicable[c.CaseId] = CaseApplicability.Check(c, subject.Capabilities, request.ToolMode, request.Judge != null, request.MaxContextTokens);

            RunBudget budget = new RunBudget(request.MaxTokensTotal, request.MaxCostUsd, request.Pricing);
            RequestGateway gateway = new RequestGateway(subject, new RateLimiter(request.RequestsPerMinute), budget, request.MaxRetries, request.RetryBaseDelayMs);
            TrialRunSettings runSettings = new TrialRunSettings
            {
                Sampling = request.Sampling,
                MaxToolIterations = request.MaxToolIterations,
                SandboxRoot = request.SandboxRoot,
                KeepSandboxes = request.KeepSandboxes,
                ToolsEnabled = request.ToolMode != ToolModeEnum.Off
            };

            List<string> warnings = new List<string>(generation.Warnings);
            RunState state = new RunState(cases, notApplicable, request.Trials);
            using (CancellationTokenSource runCts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                gateway.OnBudgetExceeded = () =>
                {
                    state.BudgetExceeded = true;
                    try { runCts.Cancel(); } catch (ObjectDisposedException) { }
                };
                state.OnStop = () =>
                {
                    try { runCts.Cancel(); } catch (ObjectDisposedException) { }
                };
                gateway.OnRetry = msg => Raise(Events.Retry, new TrialEvent { Message = msg });

                Report(progress, state.Snapshot(EvaluationPhaseEnum.Running, budget, null));
                using (SemaphoreSlim gate = new SemaphoreSlim(request.Concurrency, request.Concurrency))
                {
                    List<Task> tasks = new List<Task>();
                    foreach (CaseInstance c in cases)
                    {
                        if (notApplicable[c.CaseId] != null) continue;
                        for (int t = 1; t <= request.Trials; t++)
                        {
                            CaseInstance testCase = c;
                            int trial = t;
                            tasks.Add(RunOneAsync(testCase, trial, gate, gateway, runSettings, request, loaded.Phrases, state, warnings, budget, progress, runCts.Token));
                        }
                    }
                    await Task.WhenAll(tasks).ConfigureAwait(false);
                }
            }

            if (state.ToolsUnsupportedReason != null)
            {
                int skipped = cases.Count(c => state.NotApplicable[c.CaseId] == state.ToolsUnsupportedReason);
                warnings.Add("The model does not support tool calling, so " + skipped.ToString(CultureInfo.InvariantCulture)
                    + " case(s) that need tools were reported as not applicable. Use a model with tool support to evaluate the agent dimensions.");
            }
            if (cases.Count > 0 && cases.All(c => state.NotApplicable[c.CaseId] != null))
                warnings.Add("No trial ran: every selected case was not applicable to this subject. See the not-applicable reasons.");

            Report(progress, state.Snapshot(EvaluationPhaseEnum.Scoring, budget, null));
            EvaluationReport report = BuildReport(request, subject, loaded, selection, cases, state, seed, started, gateway, warnings);
            AddJudgeWarning(report);
            sw.Stop();
            report.DurationMs = sw.ElapsedMilliseconds;

            if (token.IsCancellationRequested)
            {
                report.Complete = false;
                report.IncompleteReason = "canceled before every trial ran";
            }
            else if (state.BudgetExceeded)
            {
                report.Complete = false;
                report.IncompleteReason = "budget cap reached (" + DescribeBudget(request, budget) + ")";
            }
            else if (state.StoppedReason != null)
            {
                report.Complete = false;
                report.IncompleteReason = state.StoppedReason;
            }
            else
            {
                int errors = state.Errors;
                int ran = state.Graded + errors;
                double rate = ran == 0 ? 0 : (double)errors / ran;
                if (rate > request.MaxErrorRate)
                {
                    report.Complete = false;
                    report.IncompleteReason = errors.ToString(CultureInfo.InvariantCulture) + " of " + ran.ToString(CultureInfo.InvariantCulture)
                        + " trials errored (" + (rate * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%" + "), above the maximum error rate of "
                        + (request.MaxErrorRate * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
                }
            }

            List<string> secrets = request.SecretValues.Where(s => !String.IsNullOrEmpty(s)).ToList();
            if (secrets.Count > 0) report = ReportRedactor.ScrubSecrets(report, secrets);
            Report(progress, state.Snapshot(EvaluationPhaseEnum.Done, budget, null));
            return report;
        }

        /// <summary>
        /// Plan a run without sending anything: the cases, applicability and an estimate.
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
            int seed = request.Seed ?? DrawSeed();
            LoadedSuites loaded = await LoadSuitesAsync(request, token).ConfigureAwait(false);
            Selection selection = Select(loaded, request.Dimensions);
            CaseGeneration generation = Generate(loaded, selection, request, seed);
            List<CaseInstance> cases = generation.Cases;

            EvaluationPlan plan = new EvaluationPlan();
            plan.Seed = seed;
            plan.Warnings.AddRange(generation.Warnings);
            plan.Dimensions = selection.Dimensions;
            plan.Suites = loaded.Infos;
            foreach (CaseInstance c in cases)
            {
                string? reason = CaseApplicability.Check(c, request.Subject?.Capabilities, request.ToolMode, request.Judge != null, request.MaxContextTokens);
                PlannedCase pc = new PlannedCase { Case = c, Applicable = reason == null, Reason = reason, EstimatedInputTokens = (int)Math.Min(Int32.MaxValue, CaseApplicability.EstimateContextTokens(c)) };
                plan.Cases.Add(pc);
                if (reason != null) continue;
                plan.ApplicableCases++;
                plan.Trials += request.Trials;
                long requests = 0;
                long input = 0;
                long output = 0;
                foreach (SessionScript s in c.Sessions)
                {
                    long history = RequestGateway.EstimateTokens(s.System);
                    foreach (TurnScript turn in s.Turns)
                    {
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
                plan.EstimatedRequests += requests * request.Trials;
                plan.EstimatedInputTokens += input * request.Trials;
                plan.EstimatedOutputTokens += output * request.Trials;
            }
            plan.EstimatedCostUsd = RunBudget.Cost(plan.EstimatedInputTokens, plan.EstimatedOutputTokens, request.Pricing.InputPerMillionTokens, request.Pricing.OutputPerMillionTokens);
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
            return SuiteLoader.LoadAsync(sources, Generators, Graders, token);
        }

        /// <summary>
        /// Validate the suites in a folder: format, references, and a self-test that every generated case's
        /// reference response passes its own checks.
        /// </summary>
        /// <param name="directory">Suite folder, or null for the built-in suites.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Validation result.</returns>
        public async Task<SuiteValidationResult> ValidateSuitesAsync(string? directory, CancellationToken token)
        {
            SuiteValidationResult result = new SuiteValidationResult();
            EvaluationRequest request = new EvaluationRequest();
            if (directory != null) request.SuiteDirectories.Add(directory);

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

            List<LoadedSuite> targets = directory == null ? loaded.Suites : loaded.Suites.Where(s => !String.Equals(s.Source, "embedded", StringComparison.Ordinal)).ToList();
            result.Suites = targets.Count;
            result.Templates = targets.Sum(s => s.Suite.Templates.Count);
            if (directory != null && targets.Count == 0)
            {
                result.Valid = false;
                result.Errors.Add("No suite file found in '" + directory + "'. A suite is a .json file with schemaVersion, id, version, dimension and templates (see CASE_FORMAT.md); check the folder path.");
                return result;
            }

            Selection all = new Selection
            {
                Templates = targets.SelectMany(s => s.Suite.Templates.Select(t => t.Id)).ToList(),
                Dimensions = targets.Select(s => s.Suite.Dimension).Distinct().ToList()
            };
            List<CaseInstance> cases;
            try
            {
                CaseGeneration generation = GenerateCases(loaded, all, CaseTargets.ForDepth("thorough"), 1234, Int32.MaxValue, null);
                cases = generation.Cases;
                result.Warnings.AddRange(generation.Warnings);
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
            ArgumentNullException.ThrowIfNull(cases);
            ArgumentNullException.ThrowIfNull(phrases);
            List<string> errors = new List<string>();
            using (ReferenceSubject reference = new ReferenceSubject(cases))
            {
                RequestGateway gateway = new RequestGateway(reference, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialRunSettings settings = new TrialRunSettings { MaxToolIterations = 50 };
                List<string> warnings = new List<string>();
                foreach (CaseInstance c in cases)
                {
                    token.ThrowIfCancellationRequested();
                    foreach (string problem in CaseTextLint.Check(c)) errors.Add("self-test: " + c.CaseId + ": " + problem);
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
            }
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
            if (!String.Equals(report.Settings.Transcripts, "all", StringComparison.OrdinalIgnoreCase))
                throw new WaffleConfigurationException("Replay needs a report written with --transcripts all; this report kept '" + report.Settings.Transcripts + "' transcripts.");

            EvaluationRequest request = new EvaluationRequest();
            foreach (SuiteInfo s in report.Suites.Where(x => !String.Equals(x.Source, "embedded", StringComparison.Ordinal)))
                if (Directory.Exists(s.Source) && !request.SuiteDirectories.Contains(s.Source)) request.SuiteDirectories.Add(s.Source);
            if (suiteSources != null) request.SuiteSources.AddRange(suiteSources);
            LoadedSuites loaded = await LoadSuitesAsync(request, token).ConfigureAwait(false);

            List<string> warnings = new List<string>();
            foreach (SuiteInfo s in report.Suites)
            {
                SuiteInfo? now = loaded.Infos.FirstOrDefault(x => x.Id == s.Id);
                if (now == null) warnings.Add("Suite '" + s.Id + "' is no longer available; its cases keep their original grades.");
                else if (now.Sha256 != s.Sha256) warnings.Add("Suite '" + s.Id + "' changed since the run (version " + s.Version + " to " + now.Version + "); checks may differ.");
            }

            Selection selection = Select(loaded, new List<string> { report.Selection.Requested });
            Dictionary<string, SortedSet<int>> recorded = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
            foreach (CaseResult cr in report.Cases)
            {
                SortedSet<int>? set;
                if (!recorded.TryGetValue(cr.Template, out set)) recorded[cr.Template] = set = new SortedSet<int>();
                set.Add(cr.Variant);
            }
            List<CaseInstance> cases = GenerateCases(loaded, selection, recorded, report.Settings.Seed, report.Settings.MaxContextTokens);
            Dictionary<string, CaseInstance> byId = cases.ToDictionary(c => c.CaseId, StringComparer.Ordinal);

            EvaluationReport replay = Clone(report);
            replay.RunId = "wfr_" + _Ids.Generate();
            replay.Warnings.Add("Replayed from run " + report.RunId + " without calling the model.");
            replay.Warnings.AddRange(warnings);

            foreach (CaseResult cr in replay.Cases)
            {
                CaseInstance? c;
                if (!byId.TryGetValue(cr.CaseId, out c)) continue;
                foreach (TrialResult tr in cr.Trials.Where(t => t.Status == TrialStatusEnum.Graded))
                {
                    TranscriptRecord? rec;
                    if (tr.TranscriptRef == null || !replay.Transcripts.TryGetValue(tr.TranscriptRef, out rec))
                        throw new WaffleConfigurationException("Replay needs every transcript; trial " + tr.Trial + " of " + cr.CaseId + " has none.");
                    tr.Checks = await TrialGrader.GradeAsync(c, rec.Transcript, Graders, Checkers, loaded.Phrases, judge, replay.Warnings, token).ConfigureAwait(false);
                    tr.Score = TrialGrader.Score(tr.Checks);
                }
            }

            ScoringInput input = new ScoringInput { Cases = replay.Cases, Instances = byId, Seed = replay.Settings.Seed, JudgeConfigured = judge != null, JudgeKappa = judge?.Info.Kappa };
            input.Settings.BootstrapResamples = replay.Settings.BootstrapResamples;
            input.Settings.CapacityThreshold = replay.Settings.CapacityThreshold;
            ScoringOutput scored = ReportScorer.Score(input);
            replay.Dimensions = scored.Dimensions;
            replay.Overall = scored.Overall;
            replay.Strengths = scored.Strengths;
            replay.Weaknesses = scored.Weaknesses;
            if (judge != null) replay.Judge = judge.Info;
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
        /// Generate the cases of a selection from loaded suites.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="selection">Selection.</param>
        /// <param name="variants">Variants per template.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="maxContextTokens">Context limit passed to generators.</param>
        /// <returns>Cases in suite and template order.</returns>
        /// <exception cref="SuiteValidationException">A generator failed or produced an invalid case.</exception>
        public List<CaseInstance> GenerateCases(LoadedSuites loaded, Selection selection, int variants, int seed, int maxContextTokens)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(selection);
            List<CaseInstance> cases = new List<CaseInstance>();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (TemplateRef r in SelectedTemplates(loaded, selection))
            {
                for (int v = 0; v < variants; v++) cases.AddRange(GenerateVariant(loaded, r, v, seed, maxContextTokens, ids));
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
        /// not grown. Deterministic for a seed.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="selection">Selection.</param>
        /// <param name="targets">Case targets. Not null.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="maxContextTokens">Context limit passed to generators.</param>
        /// <param name="counts">Whether a case counts toward the targets (is applicable). Null counts every case.</param>
        /// <returns>Cases and warnings.</returns>
        /// <exception cref="SuiteValidationException">A generator failed or produced an invalid case.</exception>
        public CaseGeneration GenerateCases(LoadedSuites loaded, Selection selection, CaseTargets targets, int seed, int maxContextTokens, Func<CaseInstance, bool>? counts)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            ArgumentNullException.ThrowIfNull(selection);
            ArgumentNullException.ThrowIfNull(targets);
            Func<CaseInstance, bool> counted = counts ?? (c => true);
            CaseGeneration ret = new CaseGeneration();
            HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
            List<TemplateGrowth> all = SelectedTemplates(loaded, selection).Select(r => new TemplateGrowth(r)).ToList();
            foreach (IGrouping<string, TemplateGrowth> dim in all.GroupBy(g => g.Ref.Suite.Suite.Dimension))
            {
                List<TemplateGrowth> templates = dim.ToList();
                foreach (TemplateGrowth g in templates)
                {
                    Grow(loaded, g, seed, maxContextTokens, ids, counted, targets);
                    if (g.Counted == 0) g.Frozen = true;
                }
                List<IGrouping<string, TemplateGrowth>> subs = templates.GroupBy(g => g.Ref.Template.SubDimension).ToList();
                int countable = subs.Count(sg => sg.Any(g => g.Counted > 0));
                int share = Math.Max(targets.MinPerSubDimension, countable == 0 ? 0 : (targets.MinPerDimension + countable - 1) / countable);
                foreach (IGrouping<string, TemplateGrowth> sub in subs)
                {
                    List<TemplateGrowth> members = sub.ToList();
                    if (members.All(g => g.Counted == 0)) continue;
                    while (members.Sum(g => g.Counted) < share)
                    {
                        TemplateGrowth? next = members.Where(g => g.CanGrow).OrderBy(g => g.Counted).FirstOrDefault();
                        if (next == null) break;
                        Grow(loaded, next, seed, maxContextTokens, ids, counted, targets);
                    }
                    int have = members.Sum(g => g.Counted);
                    if (targets.MinPerSubDimension > 0 && have < targets.MinPerSubDimension)
                        ret.Warnings.Add("Sub-dimension " + sub.Key + " has " + have + " distinct cases, below the target of " + targets.MinPerSubDimension + ": its templates ran out of distinct cases.");
                }
                while (templates.Sum(g => g.Counted) < targets.MinPerDimension)
                {
                    TemplateGrowth? next = subs
                        .Where(sg => sg.Any(g => g.CanGrow))
                        .OrderBy(sg => sg.Sum(g => g.Counted))
                        .SelectMany(sg => sg.Where(g => g.CanGrow).OrderBy(g => g.Counted))
                        .FirstOrDefault();
                    if (next == null) break;
                    Grow(loaded, next, seed, maxContextTokens, ids, counted, targets);
                }
                int total = templates.Sum(g => g.Counted);
                if (total == 0)
                    ret.Warnings.Add("Dimension " + dim.Key + " has no applicable cases with these settings.");
                else if (total < targets.MinPerDimension)
                    ret.Warnings.Add("Dimension " + dim.Key + " has " + total + " distinct applicable cases, below the target of " + targets.MinPerDimension + ": its templates ran out of distinct cases, so its confidence may be lower.");
            }
            foreach (TemplateGrowth g in all)
            {
                ret.Cases.AddRange(g.Cases);
                ret.VariantsPerTemplate[g.Ref.Template.Id] = g.NextVariant;
                if (g.Repeats > 0) ret.RepeatsSkipped[g.Ref.Template.Id] = g.Repeats;
            }
            return ret;
        }

        /// <summary>
        /// Generate the given variants of each template, for example to rebuild the cases of a report.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="selection">Selection.</param>
        /// <param name="variants">Variant numbers per template id; templates not listed are skipped.</param>
        /// <param name="seed">Seed.</param>
        /// <param name="maxContextTokens">Context limit passed to generators.</param>
        /// <returns>Cases in suite and template order.</returns>
        /// <exception cref="SuiteValidationException">A generator failed or produced an invalid case.</exception>
        public List<CaseInstance> GenerateCases(LoadedSuites loaded, Selection selection, IReadOnlyDictionary<string, SortedSet<int>> variants, int seed, int maxContextTokens)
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
                foreach (int v in wanted) cases.AddRange(GenerateVariant(loaded, r, v, seed, maxContextTokens, ids));
            }
            return cases;
        }

        private CaseGeneration Generate(LoadedSuites loaded, Selection selection, EvaluationRequest request, int seed)
        {
            if (request.Variants != null)
                return new CaseGeneration { Cases = GenerateCases(loaded, selection, request.Variants.Value, seed, request.MaxContextTokens) };
            Subjects.SubjectCapabilities? caps = request.Subject?.Capabilities;
            bool judge = request.Judge != null;
            return GenerateCases(loaded, selection, request.Targets, seed, request.MaxContextTokens,
                c => CaseApplicability.Check(c, caps, request.ToolMode, judge, request.MaxContextTokens) == null);
        }

        private void Grow(LoadedSuites loaded, TemplateGrowth g, int seed, int maxContextTokens, HashSet<string> ids, Func<CaseInstance, bool> counted, CaseTargets targets)
        {
            int v = g.NextVariant++;
            int added = 0;
            foreach (CaseInstance c in GenerateVariant(loaded, g.Ref, v, seed, maxContextTokens, ids))
            {
                if (!g.Keys.Add(CaseKey(c)))
                {
                    g.Repeats++;
                    ids.Remove(c.CaseId);
                    continue;
                }
                g.Cases.Add(c);
                if (counted(c)) g.Counted++;
                added++;
            }
            g.RepeatsInARow = added == 0 ? g.RepeatsInARow + 1 : 0;
            if (g.RepeatsInARow >= targets.MaxRepeatsInARow || g.NextVariant >= targets.MaxVariantsPerTemplate) g.Frozen = true;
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
                    if (wanted.Contains(t.Id)) ret.Add(new TemplateRef(ls, t));
                }
            }
            return ret;
        }

        private List<CaseInstance> GenerateVariant(LoadedSuites loaded, TemplateRef r, int v, int seed, int maxContextTokens, HashSet<string> ids)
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
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is FormatException || ex is KeyNotFoundException || ex is IndexOutOfRangeException)
            {
                throw new SuiteValidationException("Generator '" + (t.Generator ?? "literal") + "' failed for template '" + t.Id + "' variant " + v + ": " + ex.Message, ex);
            }
            foreach (CaseInstance c in generated)
            {
                if (String.IsNullOrEmpty(c.Dimension)) c.Dimension = ls.Suite.Dimension;
                if (String.IsNullOrEmpty(c.SubDimension)) c.SubDimension = t.SubDimension;
                if (String.IsNullOrEmpty(c.TemplateId)) c.TemplateId = t.Id;
                if (c.Sessions.Count < 1 || c.Sessions.Any(s => s.Turns.Count < 1)) throw new SuiteValidationException("Case '" + c.CaseId + "' has no sessions or a session with no turns.");
                if (c.Graders.Count < 1) throw new SuiteValidationException("Case '" + c.CaseId + "' has no graders.");
                if (!ids.Add(c.CaseId)) throw new SuiteValidationException("Case id '" + c.CaseId + "' is generated more than once.");
            }
            return generated;
        }

        /// <summary>
        /// Parse a dimension selection against loaded suites.
        /// </summary>
        /// <param name="loaded">Loaded suites.</param>
        /// <param name="items">Selection items.</param>
        /// <returns>Selection.</returns>
        /// <exception cref="WaffleConfigurationException">Unknown or empty selection.</exception>
        public static Selection Select(LoadedSuites loaded, IEnumerable<string> items)
        {
            ArgumentNullException.ThrowIfNull(loaded);
            Dictionary<string, string> dims = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> subs = new Dictionary<string, string>(StringComparer.Ordinal);
            List<string> templates = new List<string>();
            foreach (LoadedSuite ls in loaded.Suites.OrderBy(s => DimensionCatalog.IndexOf(s.Suite.Dimension)).ThenBy(s => s.Path, StringComparer.Ordinal))
            {
                foreach (CaseTemplate t in ls.Suite.Templates)
                {
                    templates.Add(t.Id);
                    dims[t.Id] = ls.Suite.Dimension;
                    subs[t.Id] = t.SubDimension;
                }
            }
            return SelectionParser.Parse(items, templates, dims, subs);
        }

        #endregion

        #region Private-Methods

        private async Task RunOneAsync(CaseInstance testCase, int trial, SemaphoreSlim gate, RequestGateway gateway, TrialRunSettings settings, EvaluationRequest request,
            PhraseBook phrases, RunState state, List<string> warnings, RunBudget budget, IProgress<EvaluationProgress>? progress, CancellationToken token)
        {
            TrialResult result = new TrialResult { Trial = trial, Status = TrialStatusEnum.NotRun };
            TrialTranscript? transcript = null;
            bool acquired = false;
            try
            {
                await gate.WaitAsync(token).ConfigureAwait(false);
                acquired = true;
                if (token.IsCancellationRequested) return;
                bool usesTools = settings.ToolsEnabled && testCase.Sessions.Any(x => x.Tools != null);
                string? toolsReason = state.ToolsUnsupportedReason;
                if (usesTools && toolsReason != null)
                {
                    state.MarkNotApplicable(testCase, toolsReason);
                    return;
                }
                Raise(Events.TrialStarted, new TrialEvent { CaseId = testCase.CaseId, Dimension = testCase.Dimension, Trial = trial });
                TrialOutcome outcome = await TrialRunner.RunAsync(testCase, gateway, settings, token).ConfigureAwait(false);
                transcript = outcome.Transcript;
                result.DurationMs = outcome.DurationMs;
                result.Requests = outcome.Counters.Requests;
                result.Retries = outcome.Counters.Retries;
                result.Usage = new TokenUsage { InputTokens = outcome.Counters.InputTokens, OutputTokens = outcome.Counters.OutputTokens };
                if (outcome.ToolsUnsupported && usesTools)
                {
                    state.ToolsUnsupportedReason = "needs tool calling, which this model does not support (" + outcome.Error + "); run with --tools off to skip tool cases without sending them";
                    state.MarkNotApplicable(testCase, state.ToolsUnsupportedReason!);
                    return;
                }
                if (outcome.Error != null)
                {
                    result.Status = TrialStatusEnum.Error;
                    result.Score = 0;
                    result.Error = outcome.Error;
                    if (state.RecordForEarlyStop(outcome.Error, request.StopAfterIdenticalErrors)) state.OnStop?.Invoke();
                    Raise(Events.Error, new TrialEvent { CaseId = testCase.CaseId, Dimension = testCase.Dimension, Trial = trial, Result = result, Message = outcome.Error });
                }
                else
                {
                    result.Checks = await TrialGrader.GradeAsync(testCase, outcome.Transcript, Graders, Checkers, phrases, request.Judge, warnings, token).ConfigureAwait(false);
                    result.Score = TrialGrader.Score(result.Checks);
                    result.Status = TrialStatusEnum.Graded;
                    state.RecordForEarlyStop(null, request.StopAfterIdenticalErrors);
                    Raise(Events.TrialGraded, new TrialEvent { CaseId = testCase.CaseId, Dimension = testCase.Dimension, Trial = trial, Result = result });
                }
            }
            catch (OperationCanceledException)
            {
                result.Status = TrialStatusEnum.NotRun;
            }
            finally
            {
                if (acquired) gate.Release();
                string? message = null;
                if (result.Status == TrialStatusEnum.Error) message = testCase.CaseId + " trial " + trial + ": error: " + result.Error;
                else if (result.Status == TrialStatusEnum.Graded)
                {
                    CheckResult? failed = result.Checks.FirstOrDefault(c => c.Required && c.Status == CheckStatusEnum.Failed);
                    if (failed != null) message = testCase.CaseId + " trial " + trial + ": failed " + failed.Id;
                }
                state.Complete(testCase, result, transcript, request.Transcripts);
                Report(progress, state.Snapshot(EvaluationPhaseEnum.Running, budget, message));
            }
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
            report.Warnings.Add("The judge failed on " + failed.Count.ToString(CultureInfo.InvariantCulture) + " of " + judged.Count.ToString(CultureInfo.InvariantCulture)
                + " judged check(s), which were left out of the scores. First error: " + failed[0].Evidence);
        }

        private EvaluationReport BuildReport(EvaluationRequest request, ISubject subject, LoadedSuites loaded, Selection selection, List<CaseInstance> cases, RunState state,
            int seed, DateTime started, RequestGateway gateway, List<string> warnings)
        {
            EvaluationReport report = new EvaluationReport();
            report.Tool = EnvironmentCapture.Tool();
            report.RunId = "wfr_" + _Ids.Generate();
            report.StartedUtc = started;

            SubjectInfo info = subject.Info;
            report.Subject = new ReportSubject
            {
                Access = info.Access.ToString().ToLowerInvariant(),
                Provider = info.Provider,
                Endpoint = info.Endpoint == null ? null : (request.RedactEndpoint ? ReportRedactor.RedactEndpoint(info.Endpoint) : info.Endpoint),
                Model = info.Model,
                ServedModel = gateway.ServedModel ?? info.ServedModel,
                Auth = info.Auth,
                Tools = request.ToolMode == ToolModeEnum.Off ? "off" : info.Tools,
                Harness = info.Harness,
                HarnessVersion = info.HarnessVersion,
                Command = info.Command,
                Sampling = request.Sampling
            };
            if (info.Access == AccessKindEnum.Harness) report.Subject.Notes.Add("A harness result measures the model and the harness together. Do not pool results across harness versions.");
            if (request.ToolMode == ToolModeEnum.Auto) report.Subject.Notes.Add("Tool mode auto resolved to " + report.Subject.Tools + ".");
            if (request.Judge != null)
            {
                report.Judge = request.Judge.Info;
                if (request.RedactEndpoint && report.Judge.Endpoint != null) report.Judge.Endpoint = ReportRedactor.RedactEndpoint(report.Judge.Endpoint);
            }

            report.Selection = new SelectionInfo { Requested = selection.Requested, Dimensions = selection.Dimensions, SubDimensions = selection.SubDimensions };
            report.Settings = new SettingsInfo
            {
                Variants = request.Variants ?? 0,
                MinCasesPerDimension = request.Variants == null ? request.Targets.MinPerDimension : null,
                MinCasesPerSubDimension = request.Variants == null ? request.Targets.MinPerSubDimension : null,
                Trials = request.Trials,
                Seed = seed,
                BootstrapResamples = request.Scoring.BootstrapResamples,
                MaxErrorRate = request.MaxErrorRate,
                MaxContextTokens = request.MaxContextTokens,
                MaxToolIterations = request.MaxToolIterations,
                Concurrency = request.Concurrency,
                CapacityThreshold = request.Scoring.CapacityThreshold,
                Transcripts = request.Transcripts.ToString().ToLowerInvariant(),
                Label = request.Label
            };
            HashSet<string> usedSuites = new HashSet<string>(cases.Select(c => c.Dimension), StringComparer.Ordinal);
            report.Suites = loaded.Suites.Where(s => usedSuites.Contains(s.Suite.Dimension)).Select(s => new SuiteInfo { Id = s.Suite.Id, Version = s.Suite.Version, Sha256 = s.Sha256, Source = s.Source }).ToList();
            report.ConfigurationHash = ConfigurationHash.Compute(report);

            report.Provenance = EnvironmentCapture.Capture();
            report.Provenance.CommandLine = request.CommandLine;
            foreach (string dir in request.SuiteDirectories) report.Provenance.SuiteDirectories.Add(dir + " @ " + GitInfo.Capture(dir).ToString());

            int refCounter = 0;
            foreach (CaseInstance c in cases)
            {
                CaseResult cr = new CaseResult
                {
                    CaseId = c.CaseId,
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
                JudgeConfigured = request.Judge != null,
                JudgeKappa = request.Judge?.Info.Kappa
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
                JudgeRequests = request.Judge?.Requests ?? 0,
                EstimatedCostUsd = gateway.Budget.CostUsd,
                TokensEstimated = gateway.TokensEstimated
            };
            if (gateway.TokensEstimated) report.Warnings.Add("Some token counts were estimated at four characters per token because the subject does not report usage.");
            lock (warnings) report.Warnings.AddRange(warnings.Distinct().Take(200));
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

        private static int DrawSeed()
        {
            return System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, Int32.MaxValue);
        }

        private static string DescribeBudget(EvaluationRequest request, RunBudget budget)
        {
            List<string> parts = new List<string>();
            if (request.MaxTokensTotal != null) parts.Add((budget.InputTokens + budget.OutputTokens).ToString(CultureInfo.InvariantCulture) + " of " + request.MaxTokensTotal.Value.ToString(CultureInfo.InvariantCulture) + " tokens");
            if (request.MaxCostUsd != null && budget.CostUsd != null) parts.Add("$" + budget.CostUsd.Value.ToString("0.####", CultureInfo.InvariantCulture) + " of $" + request.MaxCostUsd.Value.ToString("0.####", CultureInfo.InvariantCulture));
            return String.Join(", ", parts);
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

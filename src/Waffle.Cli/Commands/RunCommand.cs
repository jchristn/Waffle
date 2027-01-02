namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Cli.Logging;
    using Waffle.Cli.Profiles;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Journaling;
    using Waffle.Judging;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Harness;
    using Waffle.Telemetry;

    /// <summary>
    /// waffle run: evaluate a subject. The JSON report goes to stdout (or --output), progress to stderr.
    /// </summary>
    public class RunCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "run"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Evaluate a subject. Writes the JSON report to stdout (or --output), progress to stderr."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "run --model <name> [options]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 0; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Run();
        }

        /// <inheritdoc />
        public Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            return ExecuteAsync(env, a, null, token);
        }

        /// <summary>
        /// Run, or resume from a journal.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="a">Arguments of the run command. Not null.</param>
        /// <param name="resume">Journal to resume, or null for a new run. Not disposed.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, FileRunJournal? resume, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            if (a.GetFlag("--no-journal") && a.Has("--journal")) throw new CliUsageException("Use either --journal or --no-journal, not both.");
            string? trace = TraceFiles.FilePath(env, a);
            ConsoleStyle style = ConsoleStyle.ForStderr(env, a.GetFlag("--no-color"));
            bool quiet = a.GetFlag("--quiet");
            CliSettings settings = new CliSettingsStore(env.ResolveConfigDirectory()).Load();

            SubjectSpec spec = SubjectResolver.ResolveSpec(env, a);
            RunProfile? profile = a.Has("--run-profile") ? RunProfileFiles.Load(env, a.GetString("--run-profile")) : null;
            EvaluationRequest request = RunOptionsMapper.ToRequest(a, settings, profile);
            RunOptionsMapper.PrevalidateDimensions(request.Dimensions);
            Dictionary<string, double> failUnder = RunOptionsMapper.ParseFailUnder(a.GetStrings("--fail-under"));
            request.SuiteDirectories = request.SuiteDirectories.Select(d => env.ResolvePath(d)).ToList();
            OutputTargets.Check(env, a, "--output", "--markdown", "--results-dir", "--journal", "--log-file", "--trace");

            bool harness = String.Equals(spec.Access, "harness", StringComparison.Ordinal);
            if (harness && !a.GetFlag("--dry-run"))
            {
                string root = request.SandboxRoot ?? Path.GetTempPath();
                if (!await HarnessConfirmation.ConfirmAsync(env, a, spec.Harness, root, "run a real agent with real tools", token).ConfigureAwait(false)) return ExitCodes.Failure;
            }

            using (CliLog log = new CliLog(a.Has("--log-file") ? env.ResolvePath(a.GetString("--log-file")!) : null))
            {
                List<string> secrets = new List<string>();
                if (!String.IsNullOrEmpty(spec.ApiKey)) secrets.Add(spec.ApiKey);
                foreach (string h in spec.Headers)
                {
                    int colon = h.IndexOf(':');
                    if (colon > 0 && colon < h.Length - 1) secrets.Add(h.Substring(colon + 1).Trim());
                }

                SubjectBuildResult built = SubjectResolver.Build(env, spec);
                secrets.AddRange(built.SecretValues);
                foreach (string w in built.Warnings) await env.Stderr.WriteLineAsync(style.Yellow("Warning: ") + w).ConfigureAwait(false);
                SubjectJudge? judge = null;
                List<SubjectJudge> named = new List<SubjectJudge>();
                List<string> unknownJudges = new List<string>();
                FileRunJournal? created = null;
                try
                {
                    judge = SubjectResolver.BuildJudge(env, a, spec.Model, secrets);
                    foreach (string name in RunProfileFiles.JudgeNames(profile))
                    {
                        SubjectJudge? j = SubjectResolver.BuildNamedJudge(env, name, spec.Model, secrets);
                        if (j == null)
                        {
                            unknownJudges.Add(name);
                            continue;
                        }
                        named.Add(j);
                        request.Judges[name] = j;
                    }
                    log.AddSecrets(secrets);
                    request.Subject = built.Subject;
                    request.Judge = judge;
                    request.SecretValues = secrets.Where(s => !String.IsNullOrEmpty(s)).Distinct().ToList();
                    request.CommandLine = CommandLineRedactor.Build(a.Raw.Prepend("run").ToList(), OptionTables.Run(), request.SecretValues, request.RedactEndpoint);
                    log.Debug("Starting: " + request.CommandLine);

                    if (failUnder.Count > 0) await CheckNamesAsync(request, failUnder.Keys, unknownJudges, token).ConfigureAwait(false);
                    await ProfileSteps.PrepareAsync(env, a, request, token).ConfigureAwait(false);
                    bool dryRun = a.GetFlag("--dry-run");
                    if (!dryRun) foreach (KeyValuePair<RunStepEnum, string> step in request.SkippedSteps.OrderBy(s => s.Key)) await env.Stderr.WriteLineAsync(style.Yellow("Warning: ") + ProfileSteps.Skipped(step.Key, step.Value)).ConfigureAwait(false);
                    if (!dryRun && resume == null && !a.Has("--max-context") && !GivesContext(profile) && built.Subject is OpenAiCompatibleSubject openAi && IsLoopback(openAi.Info.Endpoint))
                    {
                        // The size that the server gives the model, which can be far below the most the model supports. A smaller one than the
                        // default changes nothing here: the run itself then leaves out what does not fit, and says so.
                        int? window = (await openAi.LoadContextWindowAsync(token).ConfigureAwait(false)).Limit()?.Tokens;
                        if (window != null && window.Value > request.MaxContextTokens)
                        {
                            request.MaxContextTokens = Math.Min(window.Value, 2000000);
                            log.Debug("Detected a context window of " + request.MaxContextTokens.ToString(CultureInfo.InvariantCulture) + " tokens.");
                            if (!quiet)
                                await env.Stderr.WriteLineAsync("Context limit: " + request.MaxContextTokens.ToString(CultureInfo.InvariantCulture)
                                    + " tokens, detected from the local model server (pass --max-context to choose another).").ConfigureAwait(false);
                        }
                    }
                    ProfileSteps.UseContext(request);
                    if (built.Subject is HarnessSubject harnessSubject) await harnessSubject.DetectVersionAsync(token).ConfigureAwait(false);

                    WaffleEvaluator evaluator = new WaffleEvaluator();
                    if (dryRun) return await DryRunAsync(env, evaluator, request, !GivesContext(profile) && built.Subject is OpenAiCompatibleSubject local && IsLoopback(local.Info.Endpoint), token).ConfigureAwait(false);

                    JsonLinesTelemetrySink? sink = TraceFiles.Create(trace, resume != null);
                    if (sink != null)
                    {
                        request.Telemetry = TraceFiles.Options(a);
                        request.TelemetrySink = sink;
                        foreach (KeyValuePair<string, string> label in TraceFiles.Labels()) request.Labels.TryAdd(label.Key, label.Value);
                    }

                    evaluator.Events.Retry = e => log.Warn("Retry " + e.CaseId + " trial " + e.Trial + ": " + e.Message);
                    evaluator.Events.Error = e => log.Error("Error " + e.CaseId + " trial " + e.Trial + ": " + e.Message);

                    FileRunJournal? journal = resume;
                    if (journal == null && !a.GetFlag("--no-journal")) journal = created = await NewJournalAsync(env, a, spec.Model, request.Label, style).ConfigureAwait(false);
                    if (created != null)
                    {
                        // The saved depth and the detected context window may differ when the run is resumed.
                        Dictionary<string, string> settled = new Dictionary<string, string>(StringComparer.Ordinal);
                        if (profile == null) settled["--depth"] = settings.DefaultDepth;
                        if (request.ExplicitSettings(RunStepEnum.Behavior).MaxContextTokens != null) settled["--max-context"] = request.MaxContextTokens.ToString(CultureInfo.InvariantCulture);
                        if (ProfileSteps.Enabled(profile, RunStepEnum.Packs)) settled["--packs-dir"] = TaskPackCommand.Root(env, a);
                        JournalFiles.Store(env, created, a, spec.Model, request.SecretValues, settled);
                        request.Journal = created;
                    }

                    ProgressPrinter? printer = quiet ? null : new ProgressPrinter(env.Stderr, !env.StderrRedirected, style);
                    if (request.Packs != null && !quiet) request.Packs.Progress = new PackStepPrinter(env.Stderr);
                    EvaluationReport report;
                    try
                    {
                        request.RetryErroredTrials = resume != null && a.GetFlag("--retry-errors");
                        report = resume != null ? await evaluator.ResumeAsync(request, resume, printer, token).ConfigureAwait(false) : await evaluator.RunAsync(request, printer, token).ConfigureAwait(false);
                    }
                    catch (WaffleConfigurationException e)
                    {
                        if (printer != null) printer.Finish();
                        throw new CliUsageException(e.Message + JudgeHint(unknownJudges));
                    }
                    catch (OperationCanceledException)
                    {
                        if (printer != null) printer.Finish();
                        await env.Stderr.WriteLineAsync("Canceled before a report could be written.").ConfigureAwait(false);
                        return ExitCodes.Canceled;
                    }
                    if (printer != null) printer.Finish();

                    // Writing the report again must be free. The packs step is not in the journal and would run again.
                    bool journaled = journal != null && File.Exists(journal.Path) && report.Messages?.Any(m => m.Code == ReportMessageCodes.JournalFailed) != true && report.Packs == null;
                    bool written = await WriteReportsAsync(env, a, report, quiet, journaled).ConfigureAwait(false);
                    await TraceFiles.AnnounceAsync(env, sink, quiet).ConfigureAwait(false);
                    if (!quiet) await env.Stderr.WriteAsync(SummaryTable.Render(report, style, TableRenderOptions.For(env, env.Stderr, style))).ConfigureAwait(false);
                    if (!written && journaled)
                    {
                        await env.Stderr.WriteLineAsync("The results are kept in the journal. Write the reports with: " + await JournalFiles.ResumeLineAsync(env, journal!).ConfigureAwait(false)).ConfigureAwait(false);
                        await env.Stderr.WriteLineAsync("To write them somewhere else, add --output <file>. Finished trials are not sent again.").ConfigureAwait(false);
                    }
                    else if (journal != null)
                    {
                        string path = journal.Path;
                        if (!report.Complete || ProfileSteps.Interrupted(request, report, token))
                        {
                            if (!quiet && File.Exists(path))
                            {
                                await env.Stderr.WriteLineAsync("Continue this run with: " + await JournalFiles.ResumeLineAsync(env, journal).ConfigureAwait(false)).ConfigureAwait(false);
                                string? hint = await JournalFiles.RetryHintAsync(journal).ConfigureAwait(false);
                                if (hint != null) await env.Stderr.WriteLineAsync(hint).ConfigureAwait(false);
                            }
                        }
                        else if (resume != null ? JournalFiles.IsDefault(env, path) : !a.Has("--journal"))
                        {
                            await DeleteAsync(env, journal, style).ConfigureAwait(false);
                        }
                    }
                    log.Debug("Finished run " + report.RunId + " complete=" + report.Complete);

                    if (token.IsCancellationRequested) return ExitCodes.Canceled;
                    if (!written) return ExitCodes.Failure;
                    if (a.GetFlag("--publish"))
                    {
                        string pubEndpoint = (a.GetString("--publish-endpoint") ?? "https://waffletest.com").Trim().TrimEnd('/');
                        string? pubKey = a.GetString("--publish-api-key") ?? env.GetEnvironmentVariable("WAFFLETEST_API_KEY");
                        if (String.IsNullOrWhiteSpace(pubKey))
                        {
                            await env.Stderr.WriteLineAsync(style.Red("Error: ") + "--publish requires --publish-api-key or WAFFLETEST_API_KEY.").ConfigureAwait(false);
                            return ExitCodes.Failure;
                        }

                        string strippedJson = JsonReportWriter.Serialize(report);
                        int pubExit = await PublishCommand.PublishJsonAsync(
                            env,
                            strippedJson,
                            pubEndpoint,
                            pubKey.Trim(),
                            "Public",
                            a.GetString("--label"),
                            null,
                            a.GetString("--gpu"),
                            a.GetDouble("--vram-gb"),
                            a.GetString("--hosting-type"),
                            token).ConfigureAwait(false);
                        if (pubExit != ExitCodes.Success) return pubExit;
                    }
                    if (!report.Complete) return ExitCodes.Incomplete;
                    List<string> missed = CheckFailUnder(report, failUnder);
                    foreach (string m in missed) await env.Stderr.WriteLineAsync(style.Red("Below threshold: ") + m).ConfigureAwait(false);
                    return missed.Count > 0 ? ExitCodes.Failure : ExitCodes.Success;
                }
                finally
                {
                    if (created != null) created.Dispose();
                    foreach (SubjectJudge j in named) j.Dispose();
                    if (judge != null) judge.Dispose();
                    built.Subject!.Dispose();
                }
            }
        }

        private static bool GivesContext(RunProfile? profile)
        {
            if (profile == null) return false;
            StepProfile? behavior;
            return profile.Defaults.MaxContextTokens != null || (profile.Steps.TryGetValue(RunStepEnum.Behavior, out behavior) && behavior?.Settings.MaxContextTokens != null);
        }

        private static string JudgeHint(List<string> unknown)
        {
            return unknown.Count < 1 ? "" : " The waffle command takes a judge from the saved subject profile of the same name: waffle profile save " + unknown[0] + " --model <name> [options].";
        }

        private static async Task<FileRunJournal?> NewJournalAsync(CliEnvironment env, ParsedArguments a, string model, string? label, ConsoleStyle style)
        {
            if (a.Has("--journal"))
            {
                string? file = a.GetString("--journal");
                if (String.IsNullOrWhiteSpace(file)) throw new CliUsageException("--journal needs a file.");
                return JournalFiles.Create(env.ResolvePath(file));
            }
            string problem;
            try
            {
                return JournalFiles.Create(JournalFiles.NewPath(env, model, label));
            }
            catch (IOException e)
            {
                problem = e.Message;
            }
            catch (UnauthorizedAccessException e)
            {
                problem = e.Message;
            }
            // Nobody asked for this journal, so a folder that cannot be written must not stop the run.
            await env.Stderr.WriteLineAsync(style.Yellow("Warning: ") + "No journal is kept, so this run cannot be resumed: " + problem).ConfigureAwait(false);
            return null;
        }

        private static async Task DeleteAsync(CliEnvironment env, FileRunJournal journal, ConsoleStyle style)
        {
            string problem;
            try
            {
                journal.Delete();
                return;
            }
            catch (IOException e)
            {
                problem = e.Message;
            }
            catch (UnauthorizedAccessException e)
            {
                problem = e.Message;
            }
            await env.Stderr.WriteLineAsync(style.Yellow("Warning: ") + "The journal " + journal.Path + " could not be deleted: " + problem).ConfigureAwait(false);
        }

        // A name that the run does not evaluate can only fail, so say it before anything is sent.
        private static async Task CheckNamesAsync(EvaluationRequest request, IEnumerable<string> names, List<string> unknownJudges, CancellationToken token)
        {
            EvaluationPlan plan;
            try
            {
                plan = await new WaffleEvaluator().PlanAsync(request, token).ConfigureAwait(false);
            }
            catch (WaffleConfigurationException e)
            {
                throw new CliUsageException(e.Message + JudgeHint(unknownJudges));
            }
            HashSet<string> known = new HashSet<string>(plan.Cases.Select(c => c.Case.SubDimension).Concat(plan.Dimensions), StringComparer.Ordinal) { "overall" };
            List<string> unknown = names.Where(n => !known.Contains(n)).ToList();
            if (unknown.Count > 0)
                throw new CliUsageException("--fail-under names " + String.Join(", ", unknown) + ", which this run does not evaluate. It can use overall, " + String.Join(", ", plan.Dimensions) + " and their sub-dimensions: "
                    + String.Join(", ", known.Where(k => k.Contains('.', StringComparison.Ordinal)).OrderBy(k => k, StringComparer.Ordinal)) + ".");
        }

        /// <summary>
        /// List the --fail-under thresholds a report misses. Ids may be dimensions, sub-dimensions or "overall"; an
        /// id with no score counts as missed.
        /// </summary>
        /// <param name="report">Report.</param>
        /// <param name="thresholds">Id to threshold.</param>
        /// <returns>Descriptions of missed thresholds.</returns>
        public static List<string> CheckFailUnder(EvaluationReport report, Dictionary<string, double> thresholds)
        {
            CliGuard.NotNull(report, nameof(report));
            CliGuard.NotNull(thresholds, nameof(thresholds));
            List<string> missed = new List<string>();
            foreach (KeyValuePair<string, double> t in thresholds)
            {
                double? score = null;
                bool found = false;
                if (t.Key == "overall")
                {
                    found = true;
                    score = report.Overall.Score;
                }
                foreach (DimensionResult d in report.Dimensions)
                {
                    if (d.Id == t.Key)
                    {
                        found = true;
                        score = d.Score;
                    }
                    foreach (SubDimensionResult s in d.SubDimensions)
                    {
                        if (s.Id == t.Key)
                        {
                            found = true;
                            score = s.Score;
                        }
                    }
                }
                if (!found || score == null || score.Value < t.Value)
                {
                    string got = !found ? "not evaluated" : (score == null ? "no score" : score.Value.ToString("0.000", CultureInfo.InvariantCulture));
                    missed.Add(t.Key + " " + got + " (threshold " + t.Value.ToString("0.###", CultureInfo.InvariantCulture) + ")");
                }
            }
            return missed;
        }

        private static string ReasonGroup(string? reason)
        {
            if (String.IsNullOrEmpty(reason)) return "not applicable";
            int i = reason.IndexOf(" tokens of context, above the limit of ", StringComparison.Ordinal);
            if (i > 0) return "needs more context than the limit of" + reason.Substring(i + " tokens of context, above the limit of".Length) + " tokens (raise --max-context)";
            int colon = reason.IndexOf(": the prompt has about ", StringComparison.Ordinal);
            if (colon > 0) return reason.Substring(0, colon) + " with room for a reply";
            return reason;
        }

        /// <summary>
        /// True when a URL points at this machine (127.0.0.0/8, ::1 or localhost).
        /// </summary>
        /// <param name="url">URL, or null.</param>
        /// <returns>True for a loopback URL.</returns>
        public static bool IsLoopback(string? url)
        {
            Uri? uri;
            if (String.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out uri)) return false;
            if (uri.IsLoopback) return true;
            System.Net.IPAddress? ip;
            return System.Net.IPAddress.TryParse(uri.Host.Trim('[', ']'), out ip) && System.Net.IPAddress.IsLoopback(ip);
        }

        private static async Task<int> DryRunAsync(CliEnvironment env, WaffleEvaluator evaluator, EvaluationRequest request, bool wouldDetect, CancellationToken token)
        {
            EvaluationPlan plan;
            try
            {
                plan = await evaluator.PlanAsync(request, token).ConfigureAwait(false);
            }
            catch (WaffleConfigurationException e)
            {
                throw new CliUsageException(e.Message);
            }
            TextWriter o = env.Stdout;
            await o.WriteLineAsync("Dry run (no prompts sent)").ConfigureAwait(false);
            await o.WriteLineAsync("Seed:              " + plan.Seed.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
            await o.WriteLineAsync("Dimensions:        " + String.Join(", ", plan.Dimensions)).ConfigureAwait(false);
            ResolvedSettingInfo? context = SettingRows.Behavior(plan.Settings, "maxContextTokens");
            string contextNote = context != null && context.Origin == "request" ? "from --max-context"
                : context != null && context.Origin != "default" ? "from the run profile"
                : (wouldDetect ? "default; a real run asks the local model server for the model's context window and uses that when it is larger" : "default");
            await o.WriteLineAsync("Context limit:     " + (context?.Value ?? request.MaxContextTokens.ToString(CultureInfo.InvariantCulture)) + " tokens (" + contextNote + ")").ConfigureAwait(false);
            if (plan.ContextWindow != null)
                await o.WriteLineAsync("Context window:    " + plan.ContextWindow.Tokens.ToString(CultureInfo.InvariantCulture) + " tokens (" + plan.ContextWindow.Source
                    + (plan.ContextWindow.Kind == ContextWindowKindEnum.Served ? ")" : "; the server may give the model less, which a run finds out when the model is loaded)")).ConfigureAwait(false);
            await o.WriteLineAsync("Cases:             " + plan.Cases.Count.ToString(CultureInfo.InvariantCulture) + " (" + plan.ApplicableCases.ToString(CultureInfo.InvariantCulture) + " applicable)").ConfigureAwait(false);
            List<IGrouping<string, PlannedCase>> perDimension = plan.Cases.Where(c => c.Applicable).GroupBy(c => c.Case.Dimension).ToList();
            string? variants = SettingRows.Behavior(plan.Settings, "variants")?.Value;
            string perSub = SettingRows.Behavior(plan.Settings, "minCasesPerSubDimension")?.Value ?? "0";
            if (variants == null)
            {
                string target = "at least " + (SettingRows.Behavior(plan.Settings, "minCases")?.Value ?? "0") + " applicable per dimension" + (perSub != "0" ? " and " + perSub + " per sub-dimension" : "");
                await o.WriteLineAsync("Case target:       " + target).ConfigureAwait(false);
            }
            else
            {
                await o.WriteLineAsync("Variants:          " + variants + " per template (fixed)").ConfigureAwait(false);
            }
            if (perDimension.Count > 0)
            {
                IGrouping<string, PlannedCase> fewest = perDimension.OrderBy(g => g.Count()).First();
                await o.WriteLineAsync("Fewest cases:      " + fewest.Key + " (" + fewest.Count().ToString(CultureInfo.InvariantCulture) + ")").ConfigureAwait(false);
            }
            await o.WriteLineAsync("Trials:            " + plan.Trials.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
            await o.WriteLineAsync("Requests (est.):   " + plan.EstimatedRequests.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
            await o.WriteLineAsync("Input tokens:      " + plan.EstimatedInputTokens.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
            await o.WriteLineAsync("Output tokens:     " + plan.EstimatedOutputTokens.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
            if (plan.EstimatedCostUsd != null)
                await o.WriteLineAsync("Cost (est.):       " + CliText.Usd(plan.EstimatedCostUsd.Value)).ConfigureAwait(false);
            if (plan.EstimatedJudgeRequests > 0)
            {
                await o.WriteLineAsync("Judge (est.):      " + plan.EstimatedJudgeRequests.ToString(CultureInfo.InvariantCulture) + " requests, " + plan.EstimatedJudgeInputTokens.ToString(CultureInfo.InvariantCulture) + " input and "
                    + plan.EstimatedJudgeOutputTokens.ToString(CultureInfo.InvariantCulture) + " output tokens, " + (plan.EstimatedJudgeCostUsd == null ? "cost not known (no prices given)" : CliText.Usd(plan.EstimatedJudgeCostUsd.Value)) + ", not in the numbers above").ConfigureAwait(false);
            }
            foreach (IGrouping<string, PlannedCase> g in plan.Cases.Where(c => !c.Applicable).GroupBy(c => ReasonGroup(c.Reason)))
                await o.WriteLineAsync("Not applicable:    " + g.Count().ToString(CultureInfo.InvariantCulture) + (g.Count() == 1 ? " case, " : " cases, ") + g.Key).ConfigureAwait(false);
            List<string> given = SettingRows.Lines(plan.Settings, false, "  ");
            if (given.Count > 0) await o.WriteLineAsync("Settings:          " + (given.Count - 1).ToString(CultureInfo.InvariantCulture) + " given, every other setting has its default value").ConfigureAwait(false);
            foreach (string line in given) await o.WriteLineAsync(line).ConfigureAwait(false);
            foreach (string line in ProfileSteps.Describe(request)) await o.WriteLineAsync(line).ConfigureAwait(false);
            foreach (string w in plan.Warnings)
                await o.WriteLineAsync("Warning:           " + w).ConfigureAwait(false);
            if (request.Subject is HarnessSubject)
                await o.WriteLineAsync("Note:              the harness executable was run once with --version to record its version; no episode was started.").ConfigureAwait(false);
            await o.FlushAsync(token).ConfigureAwait(false);
            return ExitCodes.Success;
        }

        // Writes every report that can be written. False when one could not be; the error names its option.
        private static async Task<bool> WriteReportsAsync(CliEnvironment env, ParsedArguments a, EvaluationReport report, bool quiet, bool journaled)
        {
            string json = JsonReportWriter.Serialize(report);
            string? output = a.GetString("--output");
            string? resultsDir = a.GetString("--results-dir");
            string? markdown = a.GetString("--markdown");
            List<string> written = new List<string>();
            bool ok = true;
            bool saved = false;

            if (!String.IsNullOrEmpty(resultsDir))
            {
                string baseName = Path.Combine(env.ResolvePath(resultsDir), ReportFileNames.BaseName(report.StartedUtc, report.Subject.Model, report.Settings.Label));
                bool one = await OutputFiles.TryWriteAsync(env, "--results-dir", baseName + ".json", json, written).ConfigureAwait(false);
                saved = one;
                ok = one && await OutputFiles.TryWriteAsync(env, "--results-dir", baseName + ".md", MarkdownReportWriter.Render(report), written).ConfigureAwait(false);
            }
            if (!String.IsNullOrEmpty(markdown)) ok &= await OutputFiles.TryWriteAsync(env, "--markdown", markdown, MarkdownReportWriter.Render(report), written).ConfigureAwait(false);
            if (!String.IsNullOrEmpty(output) || String.IsNullOrEmpty(resultsDir))
            {
                bool one = await OutputFiles.TryWriteAsync(env, "--output", output, json, written).ConfigureAwait(false);
                saved |= one;
                ok &= one;
            }
            if (!saved && !journaled)
            {
                await env.Stderr.WriteLineAsync("There is no journal to write the report from again, so it goes to stdout.").ConfigureAwait(false);
                await OutputFiles.TryWriteAsync(env, "--output", null, json, written).ConfigureAwait(false);
            }
            if (!quiet) foreach (string w in written) await env.Stderr.WriteLineAsync("Wrote " + w).ConfigureAwait(false);
            return ok;
        }
    }
}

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

                    await ProfileSteps.PrepareAsync(env, a, request, token).ConfigureAwait(false);
                    bool dryRun = a.GetFlag("--dry-run");
                    if (!dryRun) foreach (KeyValuePair<RunStepEnum, string> step in request.SkippedSteps.OrderBy(s => s.Key)) await env.Stderr.WriteLineAsync(style.Yellow("Warning: ") + ProfileSteps.Skipped(step.Key, step.Value)).ConfigureAwait(false);
                    if (!dryRun && resume == null && !a.Has("--max-context") && !GivesContext(profile) && built.Subject is OpenAiCompatibleSubject openAi && IsLoopback(spec.Endpoint))
                    {
                        int? window = await openAi.DetectContextWindowAsync(token).ConfigureAwait(false);
                        if (window != null && window.Value >= 1024)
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
                    if (dryRun) return await DryRunAsync(env, evaluator, request, !GivesContext(profile) && built.Subject is OpenAiCompatibleSubject && IsLoopback(spec.Endpoint), token).ConfigureAwait(false);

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

                    await WriteReportsAsync(env, a, report, quiet, token).ConfigureAwait(false);
                    await TraceFiles.AnnounceAsync(env, sink, quiet).ConfigureAwait(false);
                    if (!quiet) await env.Stderr.WriteAsync(SummaryTable.Render(report, style, TableRenderOptions.For(env, env.Stderr, style))).ConfigureAwait(false);
                    if (journal != null)
                    {
                        string path = journal.Path;
                        if (!report.Complete || ProfileSteps.Interrupted(request, report, token))
                        {
                            if (!quiet && File.Exists(path))
                            {
                                await env.Stderr.WriteLineAsync("Continue this run with: waffle resume " + (path.Contains(' ', StringComparison.Ordinal) ? "\"" + path + "\"" : path)).ConfigureAwait(false);
                                string? hint = await JournalFiles.RetryHintAsync(journal).ConfigureAwait(false);
                                if (hint != null) await env.Stderr.WriteLineAsync(hint).ConfigureAwait(false);
                            }
                        }
                        else if (resume != null ? JournalFiles.IsDefault(env, path) : !a.Has("--journal"))
                        {
                            journal.Dispose();
                            await DeleteAsync(env, path, style).ConfigureAwait(false);
                        }
                    }
                    log.Debug("Finished run " + report.RunId + " complete=" + report.Complete);

                    if (token.IsCancellationRequested) return ExitCodes.Canceled;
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
                return new FileRunJournal(env.ResolvePath(file));
            }
            string problem;
            try
            {
                return new FileRunJournal(JournalFiles.NewPath(env, model, label));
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

        private static async Task DeleteAsync(CliEnvironment env, string path, ConsoleStyle style)
        {
            string problem;
            try
            {
                File.Delete(path);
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
            await env.Stderr.WriteLineAsync(style.Yellow("Warning: ") + "The journal " + path + " could not be deleted: " + problem).ConfigureAwait(false);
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
            await o.WriteLineAsync("Dry run (no requests sent)").ConfigureAwait(false);
            await o.WriteLineAsync("Seed:              " + plan.Seed.ToString(CultureInfo.InvariantCulture)).ConfigureAwait(false);
            await o.WriteLineAsync("Dimensions:        " + String.Join(", ", plan.Dimensions)).ConfigureAwait(false);
            ResolvedSettingInfo? context = SettingRows.Behavior(plan.Settings, "maxContextTokens");
            string contextNote = context != null && context.Origin == "request" ? "from --max-context"
                : context != null && context.Origin != "default" ? "from the run profile"
                : (wouldDetect ? "default; a real run asks the local model server for the model's context window and uses that instead" : "default");
            await o.WriteLineAsync("Context limit:     " + (context?.Value ?? request.MaxContextTokens.ToString(CultureInfo.InvariantCulture)) + " tokens (" + contextNote + ")").ConfigureAwait(false);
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
                await o.WriteLineAsync("Cost (est.):       $" + plan.EstimatedCostUsd.Value.ToString("0.00", CultureInfo.InvariantCulture)).ConfigureAwait(false);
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

        private static async Task WriteReportsAsync(CliEnvironment env, ParsedArguments a, EvaluationReport report, bool quiet, CancellationToken token)
        {
            CancellationToken none = CancellationToken.None;
            string json = JsonReportWriter.Serialize(report);
            string? output = a.GetString("--output");
            string? resultsDir = a.GetString("--results-dir");
            string? markdown = a.GetString("--markdown");
            List<string> written = new List<string>();

            if (!String.IsNullOrEmpty(resultsDir))
            {
                string baseName = ReportFileNames.BaseName(report.StartedUtc, report.Subject.Model, report.Settings.Label);
                string dir = env.ResolvePath(resultsDir);
                written.Add(await OutputFiles.WriteAsync(env, Path.Combine(dir, baseName + ".json"), json, none).ConfigureAwait(false));
                written.Add(await OutputFiles.WriteAsync(env, Path.Combine(dir, baseName + ".md"), MarkdownReportWriter.Render(report), none).ConfigureAwait(false));
            }
            if (!String.IsNullOrEmpty(markdown))
                written.Add(await OutputFiles.WriteAsync(env, markdown, MarkdownReportWriter.Render(report), none).ConfigureAwait(false));
            if (!String.IsNullOrEmpty(output) || String.IsNullOrEmpty(resultsDir))
            {
                string where = await OutputFiles.WriteAsync(env, output, json, none).ConfigureAwait(false);
                if (where != "stdout") written.Add(where);
            }
            if (!quiet)
            {
                foreach (string w in written) await env.Stderr.WriteLineAsync("Wrote " + w).ConfigureAwait(false);
            }
        }
    }
}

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
    using Waffle.Exceptions;
    using Waffle.Judging;
    using Waffle.Reporting;
    using Waffle.Subjects;
    using Waffle.Subjects.Api;
    using Waffle.Subjects.Harness;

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
        public async Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            ConsoleStyle style = ConsoleStyle.ForStderr(env, a.GetFlag("--no-color"));
            bool quiet = a.GetFlag("--quiet");
            CliSettings settings = new CliSettingsStore(env.ResolveConfigDirectory()).Load();

            SubjectSpec spec = SubjectResolver.ResolveSpec(env, a);
            EvaluationRequest request = RunOptionsMapper.ToRequest(a, settings);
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
                try
                {
                    judge = SubjectResolver.BuildJudge(env, a, spec.Model, secrets);
                    log.AddSecrets(secrets);
                    request.Subject = built.Subject;
                    request.Judge = judge;
                    request.SecretValues = secrets.Where(s => !String.IsNullOrEmpty(s)).Distinct().ToList();
                    request.CommandLine = CommandLineRedactor.Build(a.Raw.Prepend("run").ToList(), OptionTables.Run(), request.SecretValues, request.RedactEndpoint);
                    log.Debug("Starting: " + request.CommandLine);

                    bool dryRun = a.GetFlag("--dry-run");
                    if (!dryRun && !a.Has("--max-context") && built.Subject is OpenAiCompatibleSubject openAi && IsLoopback(spec.Endpoint))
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
                    if (built.Subject is HarnessSubject harnessSubject) await harnessSubject.DetectVersionAsync(token).ConfigureAwait(false);

                    WaffleEvaluator evaluator = new WaffleEvaluator();
                    if (dryRun) return await DryRunAsync(env, evaluator, request, a.Has("--max-context"), built.Subject is OpenAiCompatibleSubject && IsLoopback(spec.Endpoint), token).ConfigureAwait(false);

                    evaluator.Events.Retry = e => log.Warn("Retry " + e.CaseId + " trial " + e.Trial + ": " + e.Message);
                    evaluator.Events.Error = e => log.Error("Error " + e.CaseId + " trial " + e.Trial + ": " + e.Message);

                    ProgressPrinter? printer = quiet ? null : new ProgressPrinter(env.Stderr, !env.StderrRedirected, style);
                    EvaluationReport report;
                    try
                    {
                        report = await evaluator.RunAsync(request, printer, token).ConfigureAwait(false);
                    }
                    catch (WaffleConfigurationException e)
                    {
                        if (printer != null) printer.Finish();
                        throw new CliUsageException(e.Message);
                    }
                    catch (OperationCanceledException)
                    {
                        if (printer != null) printer.Finish();
                        await env.Stderr.WriteLineAsync("Canceled before a report could be written.").ConfigureAwait(false);
                        return ExitCodes.Canceled;
                    }
                    if (printer != null) printer.Finish();

                    await WriteReportsAsync(env, a, report, quiet, token).ConfigureAwait(false);
                    if (!quiet) await env.Stderr.WriteAsync(SummaryTable.Render(report, style, TableRenderOptions.For(env, env.Stderr, style))).ConfigureAwait(false);
                    log.Debug("Finished run " + report.RunId + " complete=" + report.Complete);

                    if (token.IsCancellationRequested) return ExitCodes.Canceled;
                    if (!report.Complete) return ExitCodes.Incomplete;
                    List<string> missed = CheckFailUnder(report, failUnder);
                    foreach (string m in missed) await env.Stderr.WriteLineAsync(style.Red("Below threshold: ") + m).ConfigureAwait(false);
                    return missed.Count > 0 ? ExitCodes.Failure : ExitCodes.Success;
                }
                finally
                {
                    if (judge != null) judge.Dispose();
                    built.Subject!.Dispose();
                }
            }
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

        private static async Task<int> DryRunAsync(CliEnvironment env, WaffleEvaluator evaluator, EvaluationRequest request, bool maxContextGiven, bool wouldDetect, CancellationToken token)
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
            string contextNote = maxContextGiven ? "from --max-context"
                : (wouldDetect ? "default; a real run asks the local model server for the model's context window and uses that instead" : "default");
            await o.WriteLineAsync("Context limit:     " + request.MaxContextTokens.ToString(CultureInfo.InvariantCulture) + " tokens (" + contextNote + ")").ConfigureAwait(false);
            await o.WriteLineAsync("Cases:             " + plan.Cases.Count.ToString(CultureInfo.InvariantCulture) + " (" + plan.ApplicableCases.ToString(CultureInfo.InvariantCulture) + " applicable)").ConfigureAwait(false);
            List<IGrouping<string, PlannedCase>> perDimension = plan.Cases.Where(c => c.Applicable).GroupBy(c => c.Case.Dimension).ToList();
            if (request.Variants == null)
            {
                string target = "at least " + request.Targets.MinPerDimension.ToString(CultureInfo.InvariantCulture) + " applicable per dimension"
                    + (request.Targets.MinPerSubDimension > 0 ? " and " + request.Targets.MinPerSubDimension.ToString(CultureInfo.InvariantCulture) + " per sub-dimension" : "");
                await o.WriteLineAsync("Case target:       " + target).ConfigureAwait(false);
            }
            else
            {
                await o.WriteLineAsync("Variants:          " + request.Variants.Value.ToString(CultureInfo.InvariantCulture) + " per template (fixed)").ConfigureAwait(false);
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

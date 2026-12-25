namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Packs;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cli;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Configuration;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// The performance and packs steps of a run profile in waffle run and waffle resume.
    /// </summary>
    public static class CliProfileStepTests
    {
        private const string _Suite = "Cli-ProfileSteps";
        private const string _Behavior = "'behavior':{'variants':2,'concurrency':1,'stopAfterIdenticalErrors':0}";
        private const string _Performance = "'performance':{'warmupIterations':0,'repetitions':2,'inputTokens':[100],'outputTokens':16,'concurrencyLevels':[1]}";
        private const string _Packs = "'packs':{'trials':1,'concurrency':1}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "CLI: performance and packs steps of a run profile", new List<TestCaseDescriptor>
            {
                Case("PacksWithConsent", "With --allow-commands the packs step runs, after its commands were printed, and changes no score", PacksWithConsentAsync, PackBuilder.NeedsShell),
                Case("PacksWithoutConsent", "Without --allow-commands the packs step is skipped with a warning, and nothing of a pack runs", PacksWithoutConsentAsync),
                Case("PacksWithoutCommands", "A pack that runs no commands needs no permission, as with waffle pack run", PacksWithoutCommandsAsync),
                Case("Performance", "The performance step runs and every output shows it", PerformanceAsync),
                Case("Skipped", "A step that cannot run is skipped with its reason and the run succeeds", SkippedAsync),
                Case("BadPacks", "Unknown packs and tasks stop the command before anything is sent", BadPacksAsync),
                Case("ProfileNamesPacks", "Without --pack the packs that the profile has settings for run", ProfileNamesPacksAsync),
                Case("ExitCodes", "Failed tasks and an incomplete step do not change the exit code", ExitCodesAsync),
                Case("Limits", "The limits of the command line apply to each step", LimitsAsync),
                Case("DryRun", "A dry run lists the steps and runs nothing", DryRunAsync),
                Case("ResumeStep", "A run stopped in the packs step keeps its journal, and resuming runs the steps but no case again", ResumeStepAsync, PackBuilder.NeedsShell),
                Case("ResumeCases", "A run stopped in the cases runs its steps when it is resumed from another folder", ResumeCasesAsync),
                Case("ResumeRepeats", "Resuming a run that errors ended repeats steps that had already run", ResumeRepeatsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body, string? skip = null)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, null, skip);
        }

        private static void Has(string text, params string[] parts)
        {
            foreach (string p in parts) CliHarness.Assert(text.Contains(p, StringComparison.Ordinal), "Expected '" + p + "' in: " + text);
        }

        private static string Folder(PackBuilder pack, params string[] steps)
        {
            string dir = CliHarness.TempDir();
            foreach (string file in pack.Files.Keys)
            {
                string path = Path.Combine(dir, "packs", pack.Id, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, pack.Files[file]);
            }
            Directory.CreateDirectory(Path.Combine(dir, "packs", pack.Id));
            File.WriteAllText(Path.Combine(dir, "packs", pack.Id, TaskPack.ManifestFileName), pack.Manifest());
            Profile(dir, steps);
            return dir;
        }

        private static void Profile(string dir, params string[] steps)
        {
            File.WriteAllText(Path.Combine(dir, "p.json"), PackBuilder.Json("{'name':'p','selection':['output.json'],'defaults':{'trials':1},'steps':{" + String.Join(",", steps.Prepend(_Behavior)) + "}}"));
        }

        // The first task passes when the agent writes the file, the second one fails.
        private static PackBuilder Bytes()
        {
            return new PackBuilder().Add("want/value.txt", "new\n").Task("a", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}", ",'reference':{'overlay':'want'}")
                .Task("b", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'fixture/value.txt'}]}");
        }

        private static PackBuilder Shell()
        {
            return new PackBuilder().Add("good/value.txt", "new").Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q new value.txt") + "]}", ",'reference':{'overlay':'good'}");
        }

        private static EchoAgent Agent()
        {
            return new EchoAgent((r, _, _) => PackAssert.WriteAsync(r.Workspace!, "value.txt", "new\n"));
        }

        private static Task<CliRunResult> InAsync(string dir, EchoSubject subject, CancellationToken token, params string[] args)
        {
            return CliHarness.RunAsync(args, env =>
            {
                env.CurrentDirectory = dir;
                env.ConfigDirectory = Path.Combine(dir, "config");
                env.SubjectFactoryOverride = CliHarness.Echo(subject, null);
            }, token);
        }

        private static Task<CliRunResult> RunAsync(string dir, EchoSubject subject, CancellationToken token, params string[] more)
        {
            List<string> args = new List<string> { "run", "--model", "m", "--run-profile", "p.json", "--seed", "4" };
            if (subject is EchoAgent) args.AddRange(new string[] { "--access", "harness", "--harness", "claude-code", "--yes" });
            args.AddRange(more);
            return InAsync(dir, subject, token, args.ToArray());
        }

        private static string Scores(EvaluationReport report)
        {
            return report.ConfigurationHash + " " + report.Overall.Score + " " + String.Join(",", report.Cases.Select(c => c.CaseId + "=" + c.Score));
        }

        private static string[] Journals(string dir)
        {
            string folder = Path.Combine(dir, "config", "journals");
            return Directory.Exists(folder) ? Directory.GetFiles(folder) : Array.Empty<string>();
        }

        private static async Task<EvaluationReport> PlainAsync(EchoSubject subject, CancellationToken token)
        {
            CliRunResult r = await RunAsync(Folder(Bytes()), subject, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Performance == null && report.Packs == null && !report.Warnings.Any(w => w.Contains(" step ", StringComparison.Ordinal)), "a profile without the steps says nothing about them");
            return report;
        }

        private static async Task PacksWithConsentAsync(CancellationToken token)
        {
            EvaluationReport plain = await PlainAsync(Agent(), token).ConfigureAwait(false);
            string dir = Folder(Shell(), _Packs);
            EchoAgent agent = Agent();
            CliRunResult r = await RunAsync(dir, agent, token, "--pack", "small", "--allow-commands", "--markdown", "r.md").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Packs != null && report.Packs.Packs.Single().Passed == 1 && agent.Tasks == 1, "the pack ran: " + String.Join("; ", report.Warnings));
            CliHarness.Assert(Scores(report) == Scores(plain), "the step changed a score or the hash");
            Has(r.Stderr, Shell().Valid().ContentHash, "grep -q new value.txt", "pack small/t trial 1: passed", "Packs step", "small v3: pass rate 100.0%");
            CliHarness.Assert(r.Stderr.IndexOf("grep -q", StringComparison.Ordinal) < r.Stderr.IndexOf("Running ", StringComparison.Ordinal), "the commands are printed before anything runs");
            Has(File.ReadAllText(Path.Combine(dir, "r.md")), "## Task packs", "### small v3", "| t | 100.0% | 1 | 0 | 0 | 0 |");
        }

        private static async Task PacksWithoutConsentAsync(CancellationToken token)
        {
            string dir = Folder(new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'waffle-no-such-program','arguments':['--now']}]}"), _Packs);
            EchoAgent agent = Agent();
            CliRunResult r = await RunAsync(dir, agent, token, "--pack", "small").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(agent.Tasks == 0 && agent.Calls > 0 && report.Packs == null && report.Cases.Count > 0, "the cases ran and the pack did not");
            Has(r.Stderr, "waffle-no-such-program --now", "The packs step of the run profile will not run", "--allow-commands");
            CliHarness.Assert(report.Warnings.Count(w => w.Contains("packs step", StringComparison.Ordinal)) == 1 && report.Warnings.Single(w => w.Contains("packs step", StringComparison.Ordinal)).Contains("--allow-commands", StringComparison.Ordinal), "one warning in the report: " + String.Join("; ", report.Warnings));
            r = await RunAsync(dir, agent, token, "--pack", "small", "--quiet").ConfigureAwait(false);
            Has(r.Stderr, "The packs step of the run profile will not run");
        }

        private static async Task PacksWithoutCommandsAsync(CancellationToken token)
        {
            EchoAgent agent = Agent();
            CliRunResult r = await RunAsync(Folder(Bytes(), _Packs), agent, token, "--pack", "small/a").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            PackResult pack = JsonReportWriter.Deserialize(r.Stdout).Packs!.Packs.Single();
            CliHarness.Assert(agent.Tasks == 1 && pack.Tasks.Single().Task == "a" && pack.Passed == 1, "only the named task ran");
        }

        private static async Task PerformanceAsync(CancellationToken token)
        {
            EvaluationReport plain = await PlainAsync(new EchoSubject("m"), token).ConfigureAwait(false);
            string dir = Folder(Bytes(), _Performance);
            CliRunResult r = await RunAsync(dir, new EchoSubject("m"), token, "--markdown", "r.md", "--output", "r.json").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(File.ReadAllText(Path.Combine(dir, "r.json")));
            CliHarness.Assert(report.Performance != null && report.Performance.Workloads.Any(w => w.Succeeded == 2), "measured: " + String.Join("; ", report.Warnings));
            CliHarness.Assert(Scores(report) == Scores(plain), "the step changed a score or the hash");
            Has(r.Stderr, "Performance step", "never enters a score", "Latency in ms", "latency/100");
            string markdown = File.ReadAllText(Path.Combine(dir, "r.md"));
            Has(markdown, "## Performance", "| latency/100 | 2 | 0 |", "Usage: ");
            CliHarness.Assert(markdown.IndexOf("## Performance", StringComparison.Ordinal) < markdown.IndexOf("## Usage and cost", StringComparison.Ordinal), "order");
            Has((await InAsync(dir, new EchoSubject("m"), token, "report", "r.json", "--format", "table").ConfigureAwait(false)).Stdout, "Performance step", "latency/100");
            Has((await InAsync(dir, new EchoSubject("m"), token, "report", "r.json", "--format", "md").ConfigureAwait(false)).Stdout, "## Performance");
        }

        private static async Task SkippedAsync(CancellationToken token)
        {
            string dir = Folder(Bytes(), _Performance, _Packs);
            CliRunResult r = await RunAsync(dir, new EchoSubject("m"), token, "--pack", "small").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Performance != null && report.Packs == null, "a model without files is measured and runs no packs");
            Has(String.Join("\n", report.Warnings), "The packs step did not run: it needs an agent that can edit files");
            r = await RunAsync(dir, Agent(), token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Performance == null && report.Packs == null, "an agent is not measured, and no pack was named");
            Has(String.Join("\n", report.Warnings), "The performance step did not run: it measures single requests", "The packs step did not run: no pack is named");
            Has(r.Stderr, "Warning: The performance step of the run profile will not run", "Warning: The packs step of the run profile will not run", "--pack <pack>");
            Profile(dir, "'performance':{'enabled':false}", "'packs':{'enabled':false}");
            r = await RunAsync(dir, Agent(), token).ConfigureAwait(false);
            CliHarness.Assert(r.ExitCode == 0 && !r.Stderr.Contains("step of the run profile", StringComparison.Ordinal), "steps that are off need no warning: " + r.Stderr);
        }

        private static async Task BadPacksAsync(CancellationToken token)
        {
            string dir = Folder(Bytes(), _Packs);
            foreach (string[] bad in new string[][] { new string[] { "nope", "There is no pack 'nope'" }, new string[] { "small/zzz", "Tasks: a, b" }, new string[] { "../packs/small/..", "no pack" } })
            {
                EchoAgent agent = Agent();
                CliRunResult r = await RunAsync(dir, agent, token, "--pack", bad[0]).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 1);
                Has(r.Stderr, bad[1]);
                CliHarness.Assert(agent.Calls == 0 && agent.Tasks == 0 && Journals(dir).Length == 0, "nothing was sent");
            }
            CliHarness.ExpectExit(await RunAsync(dir, Agent(), token, "--pack", " ").ConfigureAwait(false), 2);
            Profile(dir, _Performance);
            CliRunResult off = await RunAsync(dir, Agent(), token, "--pack", "small").ConfigureAwait(false);
            CliHarness.ExpectExit(off, 2);
            Has(off.Stderr, "--pack needs a run profile that turns the packs step on");
        }

        private static async Task ProfileNamesPacksAsync(CancellationToken token)
        {
            foreach (string named in new string[] { "'packs':{'trials':1,'packs':{'small':{'trials':2}}}", "'packs':{'trials':1,'tasks':{'small/a':{'trials':2}}}" })
            {
                EchoAgent agent = Agent();
                CliRunResult r = await RunAsync(Folder(Bytes(), named), agent, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(agent.Tasks == (named.Contains("'tasks'", StringComparison.Ordinal) ? 3 : 4), "both tasks of the pack run, got " + agent.Tasks);
            }
        }

        private static async Task ExitCodesAsync(CancellationToken token)
        {
            string dir = Folder(Bytes(), "'packs':{'trials':2,'concurrency':1,'limits':{'maxRequests':3}}");
            EchoAgent idle = new EchoAgent((r, _, _) => PackAssert.WriteAsync(r.Workspace!, "value.txt", "wrong\n"));
            CliRunResult r = await RunAsync(dir, idle, token, "--pack", "small", "--fail-under", "output=0").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Complete && !report.Packs!.Complete && report.Packs.Packs.Single().Passed == 0 && Journals(dir).Length == 0, "the run is complete though its step is not");
            Has(r.Stderr, "Incomplete: ", "0 passed");
        }

        private static async Task LimitsAsync(CancellationToken token)
        {
            string dir = Folder(Bytes(), _Performance, _Packs);
            foreach (EchoSubject subject in new EchoSubject[] { new EchoSubject("m"), Agent() })
            {
                CliEnvironment env = CliHarness.Env(new StringWriter(), new StringWriter(), null);
                env.CurrentDirectory = dir;
                ParsedArguments a = RunOptionsMapper.ParseRun(new string[] { "--pack", "small", "--max-requests", "7", "--max-tokens-total", "8", "--max-cost-usd", "9", "--price-input", "1" });
                EvaluationRequest request = RunOptionsMapper.ToRequest(a, null, RunProfileFiles.Load(env, "p.json"));
                request.Subject = subject;
                await ProfileSteps.PrepareAsync(env, a, request, token).ConfigureAwait(false);
                RunLimits limits = (subject is EchoAgent ? request.Packs!.Limits : request.Performance!.Settings!.Limits)!;
                CliHarness.Assert(limits.MaxRequests == 7 && limits.MaxTokens == 8 && limits.MaxCostUsd == 9, "limits");
                ProfileSteps.UseContext(request);
                CliHarness.Assert(request.Performance?.Settings!.MaxContextTokens == null, "no context window was given");
                request.MaxContextTokens = 8192;
                ProfileSteps.UseContext(request);
                CliHarness.Assert(request.Performance == null || (request.Performance.Settings!.MaxContextTokens == 8192 && request.Performance.Settings.Limits == limits), "the context window of the run");
            }
            CliRunResult r = await RunAsync(Folder(Bytes(), "'packs':{'trials':50,'concurrency':1}"), Agent(), token, "--pack", "small", "--max-requests", "40").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            PackEvaluation packs = JsonReportWriter.Deserialize(r.Stdout).Packs!;
            CliHarness.Assert(!packs.Complete && packs.Requests == 40, "the step stops at the limit of the command line: " + packs.Requests);
        }

        private static async Task DryRunAsync(CancellationToken token)
        {
            string dir = Folder(Shell(), _Performance, _Packs);
            EchoAgent agent = Agent();
            CliRunResult r = await RunAsync(dir, agent, token, "--pack", "small", "--allow-commands", "--dry-run").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            Has(r.Stdout, "Packs step:        1 task of small", "Warning:           The performance step of the run profile will not run");
            CliHarness.Assert(agent.Calls == 0 && agent.Tasks == 0 && Journals(dir).Length == 0, "nothing ran");
            EchoSubject model = new EchoSubject("m");
            r = await RunAsync(dir, model, token, "--price-input", "1", "--dry-run").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            Has(r.Stdout, "Performance step:  ", " requests before retries, up to $");
            CliHarness.Assert(model.Calls == 0, "nothing was sent");
        }

        private static async Task ResumeStepAsync(CancellationToken token)
        {
            string dir = Folder(Shell(), _Packs);
            EvaluationReport whole = JsonReportWriter.Deserialize((await RunAsync(dir, Agent(), token, "--pack", "small", "--allow-commands").ConfigureAwait(false)).Stdout);
            string journal;
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                EchoAgent stopped = new EchoAgent(async (r, _, t) =>
                {
                    await stop.CancelAsync().ConfigureAwait(false);
                    await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                });
                CliRunResult first = await RunAsync(dir, stopped, stop.Token, "--pack", "small", "--allow-commands").ConfigureAwait(false);
                CliHarness.ExpectExit(first, 130);
                journal = Journals(dir).Single();
                Has(first.Stderr, "Continue this run with: waffle resume " + journal);
                EvaluationReport partial = JsonReportWriter.Deserialize(first.Stdout);
                CliHarness.Assert(partial.Complete && Scores(partial) == Scores(whole), "the cases were complete");
            }
            CliHarness.Assert(!File.ReadAllText(journal).Contains("\\u0022--allow-commands", StringComparison.Ordinal), "the journal must not carry the permission");
            EchoAgent agent = Agent();
            CliRunResult refused = await InAsync(dir, agent, token, "resume", journal).ConfigureAwait(false);
            CliHarness.ExpectExit(refused, 2);
            Has(refused.Stderr, "--allow-commands", "do not keep that permission");
            CliHarness.Assert(agent.Calls + agent.Tasks == 0 && File.Exists(journal), "nothing ran and the journal is still there");
            CliRunResult r = await InAsync(dir, agent, token, "resume", journal, "--allow-commands").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(agent.Calls == 0 && agent.Tasks == 1 && report.Packs!.Packs.Single().Passed == 1, "only the step ran");
            CliHarness.Assert(Scores(report) == Scores(whole) && report.RunId != whole.RunId && Journals(dir).Length == 0, "the same scores, and the journal is gone");
        }

        private static async Task ResumeCasesAsync(CancellationToken token)
        {
            string dir = Folder(Bytes(), _Packs);
            string journal;
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                EchoAgent first = Agent();
                first.CancelSource = stop;
                first.CancelAfter = 2;
                CliRunResult stopped = await RunAsync(dir, first, stop.Token, "--pack", "small").ConfigureAwait(false);
                CliHarness.ExpectExit(stopped, 130);
                CliHarness.Assert(first.Tasks == 0, "no step after a stop");
                journal = Journals(dir).Single();
            }
            EchoAgent agent = Agent();
            CliRunResult r = await CliHarness.RunAsync(new string[] { "resume", journal }, env =>
            {
                env.ConfigDirectory = Path.Combine(dir, "config");
                env.SubjectFactoryOverride = CliHarness.Echo(agent, null);
            }, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            EvaluationReport report = JsonReportWriter.Deserialize(r.Stdout);
            CliHarness.Assert(report.Complete && report.Packs != null && agent.Tasks == 2, "the packs are found from another folder: " + String.Join("; ", report.Warnings));
        }

        private static async Task ResumeRepeatsAsync(CancellationToken token)
        {
            string dir = Folder(Bytes(), _Packs);
            EchoAgent first = Agent();
            first.FailEvery = 2;
            CliRunResult r = await RunAsync(dir, first, token, "--pack", "small").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 3);
            CliHarness.Assert(first.Tasks == 2 && JsonReportWriter.Deserialize(r.Stdout).Packs != null, "errors in cases do not keep the steps from running");
            EchoAgent agent = Agent();
            r = await InAsync(dir, agent, token, "resume", Journals(dir).Single(), "--retry-errors").ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(agent.Tasks == 2 && JsonReportWriter.Deserialize(r.Stdout).Packs != null, "the step ran again, as documented");
        }
    }
}

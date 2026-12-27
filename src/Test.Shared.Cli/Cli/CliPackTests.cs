namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Packs;
    using Touchstone.Core;
    using Waffle.Cli;
    using Waffle.Packs;
    using Waffle.Subjects;

    /// <summary>
    /// waffle pack list, show, validate, convert and run.
    /// </summary>
    public static class CliPackTests
    {
        private const string _Suite = "CliPack";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "CLI: task packs", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "List", "list shows the shipped packs and marks invalid ones", ListAsync),
                new TestCaseDescriptor(_Suite, "Show", "show prints tasks, commands and the hash, with control characters made visible", ShowAsync),
                new TestCaseDescriptor(_Suite, "Validate", "validate skips commands until they are allowed and reports problems", ValidateAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "Convert", "convert lists what it could not map", ConvertAsync),
                new TestCaseDescriptor(_Suite, "RunNeedsConsent", "run prints commands and hash, then stops without --allow-commands", ConsentAsync),
                new TestCaseDescriptor(_Suite, "Run", "run evaluates an agent, prints pass rates and writes JSON", RunAsync),
                new TestCaseDescriptor(_Suite, "RunLimit", "run exits 3 when a limit stops it", RunLimitAsync),
                new TestCaseDescriptor(_Suite, "RunNeedsAgent", "run refuses a subject that cannot edit files", RunNeedsAgentAsync),
                new TestCaseDescriptor(_Suite, "RunCommand", "run lets a command work in a folder of its own for each trial, after a confirmation", RunCommandAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "StepCommand", "The packs step of a run lets a command work too, once it is allowed", StepCommandAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "FailedOutput", "validate prints the last lines of a command that fails with the reference or in the checks", FailedOutputAsync, null, PackBuilder.NeedsShell),
                new TestCaseDescriptor(_Suite, "Names", "Every name that list and errors print works in the other commands, and ./packs does not hide the shipped packs", NamesAsync),
                new TestCaseDescriptor(_Suite, "Usage", "Wrong arguments exit 2 and unknown packs exit 1", UsageAsync)
            });
        }

        private static string Write(PackBuilder b, string? name = null)
        {
            string root = CliHarness.TempDir();
            string folder = Path.Combine(root, name ?? b.Id);
            foreach (string file in b.Files.Keys)
            {
                string path = Path.Combine(folder, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, b.Files[file]);
            }
            File.WriteAllText(Path.Combine(folder, TaskPack.ManifestFileName), b.Manifest());
            return root;
        }

        private static PackBuilder Bytes()
        {
            return new PackBuilder().Add("want/value.txt", "new\n").Task("a", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}", ",'reference':{'overlay':'want'}")
                .Task("b", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'fixture/value.txt'}]}");
        }

        private static Task<CliRunResult> CliAsync(CancellationToken token, params string[] args)
        {
            return CliHarness.RunAsync(args, null, token);
        }

        private static async Task ListAsync(CancellationToken token)
        {
            CliRunResult r = await CliAsync(token, "pack", "list").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            foreach (string id in new string[] { "csharp", "go", "java", "javascript", "php", "python", "ruby", "rust", "workbench" })
                CliHarness.Assert(r.Stdout.Split('\n').Any(l => l.StartsWith(id + " ", StringComparison.Ordinal) && l.Contains(id == "workbench" ? " 3 tasks" : " 10 tasks", StringComparison.Ordinal) && !l.Contains("INVALID", StringComparison.Ordinal)), id + " ships with the tool: " + r.Stdout);
            r = await CliAsync(token, "pack", "list", "--packs-dir", Write(new PackBuilder())).ConfigureAwait(false);
            PackAssert.Contains(r.Stdout, "INVALID", "an invalid pack");
        }

        private static async Task ShowAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder { Extra = "'environment':{'MODE':'x'}," }.Task("t", "{'type':'command','commands':[{'executable':'rm','arguments':['-rf','a b\\u001b[2K\\u202e']}]}");
            string root = Write(b);
            foreach (string name in new string[] { "small", Path.Combine(root, "small") })
            {
                CliRunResult r = await CliAsync(token, "pack", "show", name, "--packs-dir", root).ConfigureAwait(false);
                CliHarness.ExpectExit(r, ExitCodes.Success);
                PackAssert.Contains(r.Stdout, b.Valid().ContentHash, "hash");
                PackAssert.Contains(r.Stdout, "rm -rf", "command");
                PackAssert.Contains(r.Stdout, "MODE=x", "environment");
                CliHarness.Assert(!r.Stdout.Contains('\u001b') && !r.Stdout.Contains('\u202e'), "nothing can hide a command on a terminal");
            }
        }

        private static async Task ValidateAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder().Add("good/value.txt", "new").Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q new value.txt") + "]}", ",'reference':{'overlay':'good'}");
            string root = Write(b);
            CliRunResult r = await CliAsync(token, "pack", "validate", "small", "--packs-dir", root).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            PackAssert.Contains(r.Stdout, "VALID SO FAR small", "not proven");
            PackAssert.Contains(r.Stderr, "--allow-commands", "hint");
            CliHarness.ExpectExit(await CliAsync(token, "pack", "validate", "small", "--packs-dir", root, "--require-complete").ConfigureAwait(false), ExitCodes.Failure);
            r = await CliAsync(token, "pack", "validate", "--packs-dir", root, "--allow-commands", "--require-complete").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            PackAssert.Contains(r.Stdout, "VALID small " + b.Valid().ContentHash, "proven");
            PackAssert.Contains(r.Stderr, "grep -q new value.txt", "commands are announced");
            r = await CliAsync(token, "pack", "validate", "--packs-dir", Write(new PackBuilder { Extra = "'zzz':1," })).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Failure);
            PackAssert.Contains(r.Stdout, "$.zzz", "problem path");
            PackAssert.Contains(r.Stdout, "$.tasks", "every problem");
        }

        private static async Task ConvertAsync(CancellationToken token)
        {
            string root = CliHarness.TempDir();
            Directory.CreateDirectory(Path.Combine(root, "in", "fixture"));
            File.WriteAllText(Path.Combine(root, "in", "fixture", "x"), "x");
            File.WriteAllText(Path.Combine(root, "in", "other-pack.json"), PackBuilder.Json("{'id':'o','name':'O','version':1,'color':'red','fixture':{'path':'fixture','defaultBranch':'main'},'tasks':[{'id':'t','title':'T','prompt':'p','grader':{'type':'command','commands':[{'executable':'x'}]}}]}"));
            CliRunResult r = await CliAsync(token, "pack", "convert", Path.Combine(root, "in"), Path.Combine(root, "out"), "--verdicts", "PASS, FAIL").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            PackAssert.Contains(r.Stdout, "could not be mapped: 1", "the branch is not counted");
            PackAssert.Contains(r.Stdout, "left out on purpose: $.fixture.defaultBranch", "the branch is listed");
            Core.CoreAssert.Equal("FAIL,PASS", String.Join(",", (await TaskPackLoader.LoadAsync(Path.Combine(root, "out"), token).ConfigureAwait(false)).Manifest.Verdicts), "verdicts");
            PackAssert.Contains(r.Stdout, "$.color = \"red\"", "unmapped field");
            PackAssert.Contains(r.Stdout, "needs a reference", "to do");
            CliHarness.ExpectExit(await CliAsync(token, "pack", "show", Path.Combine(root, "out")).ConfigureAwait(false), ExitCodes.Success);
            CliHarness.ExpectExit(await CliAsync(token, "pack", "convert", Path.Combine(root, "in"), Path.Combine(root, "out")).ConfigureAwait(false), ExitCodes.Failure);
        }

        private static async Task<CliRunResult> RunAgentAsync(FakeAgent agent, string root, CancellationToken token, params string[] more)
        {
            List<string> args = new List<string> { "pack", "run", "--packs-dir", root, "--access", "harness", "--harness", "claude-code", "--model", "m", "--yes" };
            args.AddRange(more);
            return await CliHarness.RunAsync(args.ToArray(), env => env.SubjectFactoryOverride = _ => new SubjectBuildResult { Subject = agent }, token).ConfigureAwait(false);
        }

        private static FakeAgent Agent()
        {
            return new FakeAgent(async (r, _, _) =>
            {
                await PackAssert.WriteAsync(r.Workspace!, "value.txt", "new\n").ConfigureAwait(false);
                return "done";
            });
        }

        private static async Task ConsentAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'waffle-no-such-program','arguments':['--now']}]}");
            FakeAgent agent = Agent();
            CliRunResult r = await RunAgentAsync(agent, Write(b), token, "small").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Usage);
            PackAssert.Contains(r.Stderr, "waffle-no-such-program --now", "command");
            PackAssert.Contains(r.Stderr, b.Valid().ContentHash, "hash");
            PackAssert.Contains(r.Stderr, "--allow-commands", "what to do");
            CliHarness.Assert(agent.Calls == 0, "the agent did not run");
            CliHarness.ExpectExit(await RunAgentAsync(agent, Write(b), token, "small", "--allow-commands", "--trials", "1").ConfigureAwait(false), ExitCodes.Success);
        }

        private static async Task RunAsync(CancellationToken token)
        {
            string root = Write(Bytes());
            string json = Path.Combine(CliHarness.TempDir(), "r.json");
            CliRunResult r = await RunAgentAsync(Agent(), root, token, "small", "--trials", "2", "--output", json).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            PackAssert.Contains(r.Stdout, "small v3: pass rate 50.0%", "summary");
            PackAssert.Contains(r.Stdout, "2 passed, 2 failed", "counts");
            using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(json)))
                CliHarness.Assert(doc.RootElement.GetProperty("packs")[0].GetProperty("tasks").GetArrayLength() == 2, "JSON results");
            r = await RunAgentAsync(Agent(), root, token, "small/a", "--trials", "1", "--output", "-").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            using (JsonDocument doc = JsonDocument.Parse(r.Stdout)) CliHarness.Assert(doc.RootElement.GetProperty("packs")[0].GetProperty("passRate").GetDouble() == 1, "only task a, and only JSON on stdout");
        }

        private static async Task RunLimitAsync(CancellationToken token)
        {
            string profile = Path.Combine(CliHarness.TempDir(), "p.json");
            File.WriteAllText(profile, PackBuilder.Json("{'schemaVersion':'1.0','name':'short','steps':{'packs':{'trials':3,'limits':{'maxRequests':2}}}}"));
            CliRunResult r = await RunAgentAsync(Agent(), Write(Bytes()), token, "small", "--run-profile", profile).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Incomplete);
            PackAssert.Contains(r.Stdout, "Incomplete: the limit of 2 requests", "reason");
        }

        private static async Task RunNeedsAgentAsync(CancellationToken token)
        {
            CliRunResult r = await CliHarness.RunAsync(new string[] { "pack", "run", "small", "--packs-dir", Write(Bytes()), "--endpoint", "http://localhost:1", "--model", "m" }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Usage);
            PackAssert.Contains(r.Stderr, "--access harness", "what to do");
        }

        private static async Task RunCommandAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string seen = Path.Combine(dir, "seen");
            string script = Path.Combine(dir, "worker.sh");
            // Notes its folder, its prompt and what it finds there.
            await File.WriteAllTextAsync(script, "#!/bin/sh\nprompt=$(cat)\necho \"$(pwd)|$(cat value.txt)|$prompt\" | head -1 >> '" + seen + "'\necho new > value.txt\necho done\n", token).ConfigureAwait(false);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            string root = Write(Bytes());
            string[] args = new string[] { "pack", "run", "small/a", "--packs-dir", root, "--access", "command", "--command", "./worker.sh", "--trials", "2", "--output", "r.json" };
            CliRunResult r = await CliHarness.RunAsync(args, env => env.CurrentDirectory = dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Usage);
            CliHarness.Assert(r.Stderr.Contains("Command './worker.sh' will run once per trial", StringComparison.Ordinal) && r.Stderr.Contains("--yes", StringComparison.Ordinal) && !File.Exists(seen), "nothing ran before --yes: " + r.Stderr);
            args[8] = script;
            r = await CliHarness.RunAsync(args.Append("--yes").ToArray(), env => env.CurrentDirectory = dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            PackAssert.Contains(r.Stdout, "small v3: pass rate 100.0%", "summary");
            string[] trials = await File.ReadAllLinesAsync(seen, token).ConfigureAwait(false);
            CliHarness.Assert(trials.Length == 2 && trials.Select(t => t.Split('|')[0]).Distinct().Count() == 2 && trials.All(t => t.Split('|')[1] != "new" && t.Split('|')[2].Length > 0), "each trial has fresh files and the prompt: " + String.Join("; ", trials));
            CliHarness.Assert(trials.All(t => !Directory.Exists(t.Split('|')[0])), "the folders are gone");
            using (JsonDocument doc = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(dir, "r.json"), token).ConfigureAwait(false))) CliHarness.Assert(doc.RootElement.GetProperty("packs").GetArrayLength() == 1, "JSON");
            // The commands of the pack need their own permission.
            string needs = Write(new PackBuilder().Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q new value.txt") + "]}"));
            string[] run = new string[] { "pack", "run", "small", "--packs-dir", needs, "--access", "command", "--command", script, "--trials", "1", "--yes" };
            CliHarness.ExpectExit(await CliAsync(token, run).ConfigureAwait(false), ExitCodes.Usage);
            CliHarness.Assert((await File.ReadAllLinesAsync(seen, token).ConfigureAwait(false)).Length == 2, "nothing ran");
            r = await CliAsync(token, run.Append("--allow-commands").ToArray()).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            PackAssert.Contains(r.Stdout, "pass rate 100.0%", "with permission");
        }

        private static async Task StepCommandAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string profile = Path.Combine(dir, "p.json");
            await File.WriteAllTextAsync(profile, PackBuilder.Json("{'schemaVersion':'1.0','name':'packs only','steps':{'behavior':{'enabled':false},'packs':{'trials':1}}}"), token).ConfigureAwait(false);
            string[] args = new string[] { "run", "--access", "command", "--command", "/bin/sh", "--command-arg=-c", "--command-arg=cat > /dev/null; echo new > value.txt; echo done", "--run-profile", profile, "--pack", "small/a", "--packs-dir", Write(Bytes()), "--output", "r.json", "--no-journal" };
            CliRunResult r = await CliHarness.RunAsync(args, env => env.CurrentDirectory = dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Usage);
            PackAssert.Contains(r.Stderr, "--yes", "asks first");
            CliHarness.ExpectExit(await CliHarness.RunAsync(args.Append("--dry-run").ToArray(), env => env.CurrentDirectory = dir, token).ConfigureAwait(false), ExitCodes.Success);
            r = await CliHarness.RunAsync(args.Append("--yes").ToArray(), env => env.CurrentDirectory = dir, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            Waffle.Reporting.EvaluationReport report = Waffle.Reporting.JsonReportWriter.Deserialize(await File.ReadAllTextAsync(Path.Combine(dir, "r.json"), token).ConfigureAwait(false));
            CliHarness.Assert(report.Packs != null && report.Packs.Packs.Single().Passed == 1, "the task passed: " + r.Stderr);
        }

        private static async Task FailedOutputAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder().Add("good/value.txt", "new").Add("fixture/t.sh", "i=1\nwhile [ $i -le 30 ]; do echo line $i; i=$((i+1)); done\nprintf 'red \\033[31mtext\\n' >&2\nexit 1\n")
                .Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("sh t.sh") + "]}", ",'reference':{'overlay':'good'}");
            CliRunResult r = await CliAsync(token, "pack", "validate", "small", "--packs-dir", Write(b), "--allow-commands").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Failure);
            PackAssert.Contains(r.Stdout, "| line 30", "the last lines");
            PackAssert.Contains(r.Stdout, "earlier lines", "says that there was more");
            CliHarness.Assert(!r.Stdout.Contains("line 5\n", StringComparison.Ordinal) && !r.Stdout.Contains('\u001b'), "not all lines, and nothing that changes the terminal: " + r.Stdout);
            b = new PackBuilder { Extra = "'checks':{'test':[" + PackBuilder.Sh("echo the check says why; exit 3") + "]}," }.Add("good/value.txt", "new").Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("grep -q new value.txt") + "]}", ",'reference':{'overlay':'good'}");
            r = await CliAsync(token, "pack", "validate", "small", "--packs-dir", Write(b), "--allow-commands").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Failure);
            PackAssert.Contains(r.Stdout, "    | the check says why", "output of a check on its own line");
        }

        private static async Task NamesAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            string packs = Path.Combine(dir, "packs");
            Directory.CreateDirectory(packs);
            Directory.Move(Path.Combine(Write(Bytes()), "small"), Path.Combine(packs, "mine"));
            Task<CliRunResult> Here(params string[] args) => CliHarness.RunAsync(args, env => env.CurrentDirectory = dir, token);
            CliRunResult r = await Here("pack", "list").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Success);
            string mine = r.Stdout.Split('\n').Single(l => l.StartsWith("mine ", StringComparison.Ordinal));
            PackAssert.Contains(mine, "(id small)", "the id is there too");
            CliHarness.Assert(r.Stdout.Split('\n').Any(l => l.StartsWith("python ", StringComparison.Ordinal)), "the shipped packs are listed: " + r.Stdout);
            foreach (string name in new string[] { "mine", "small", "packs/mine", "python" }) CliHarness.ExpectExit(await Here("pack", "show", name).ConfigureAwait(false), ExitCodes.Success);
            CliHarness.ExpectExit(await Here("pack", "show", "python", "--packs-dir", "packs").ConfigureAwait(false), ExitCodes.Failure);
            // A folder comes before an id, and an id that two packs have is no name.
            Directory.CreateDirectory(Path.Combine(packs, "other"));
            foreach (string file in Directory.GetFiles(Path.Combine(packs, "mine"), "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(packs, "other", Path.GetRelativePath(Path.Combine(packs, "mine"), file));
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                File.Copy(file, to);
            }
            r = await Here("pack", "show", "small").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Failure);
            CliHarness.Assert(r.Stderr.Contains("mine", StringComparison.Ordinal) && r.Stderr.Contains("other", StringComparison.Ordinal), "names both folders: " + r.Stderr);
            // The hints for an invalid pack work as they are printed.
            File.WriteAllText(Path.Combine(packs, "mine", TaskPack.ManifestFileName), "{}");
            r = await Here("pack", "list").ConfigureAwait(false);
            PackAssert.Contains(r.Stdout, "INVALID", "marked");
            PackAssert.Contains(r.Stdout, "waffle pack validate mine'", "hint");
            r = await Here("pack", "validate", "mine").ConfigureAwait(false);
            CliHarness.Assert(r.ExitCode == ExitCodes.Failure && r.Stdout.Contains("INVALID", StringComparison.Ordinal), "the hint finds it: " + r.Stderr);
            r = await Here("pack", "run", "mine", "--model", "m", "--access", "command", "--command", "x").ConfigureAwait(false);
            PackAssert.Contains(r.Stderr, "waffle pack validate mine'", "hint of run");
        }

        private static async Task UsageAsync(CancellationToken token)
        {
            string root = Write(Bytes());
            foreach (string[] args in new string[][] { new string[] { "pack" }, new string[] { "pack", "fly" }, new string[] { "pack", "show" }, new string[] { "pack", "convert", "a" }, new string[] { "pack", "run" }, new string[] { "pack", "list", "x" }, new string[] { "pack", "list", "--trials", "0" } })
                CliHarness.ExpectExit(await CliAsync(token, args).ConfigureAwait(false), ExitCodes.Usage);
            foreach (string name in new string[] { "nope", "../small", "/", "small/a" })
                CliHarness.ExpectExit(await CliAsync(token, "pack", "show", name, "--packs-dir", root).ConfigureAwait(false), ExitCodes.Failure);
            CliRunResult r = await RunAgentAsync(Agent(), root, token, "small/zzz").ConfigureAwait(false);
            CliHarness.ExpectExit(r, ExitCodes.Failure);
            PackAssert.Contains(r.Stderr, "Tasks: a, b", "lists the tasks");
        }
    }
}

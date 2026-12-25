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
            foreach (string id in new string[] { "csharp", "go", "java", "javascript", "php", "python", "ruby", "rust" })
                CliHarness.Assert(r.Stdout.Split('\n').Any(l => l.StartsWith(id + " ", StringComparison.Ordinal) && l.Contains("10 tasks", StringComparison.Ordinal) && !l.Contains("INVALID", StringComparison.Ordinal)), id + " ships with the tool: " + r.Stdout);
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

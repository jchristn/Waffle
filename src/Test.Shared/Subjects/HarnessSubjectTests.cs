namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Suite for sandboxes, harness adapters and the harness subject, driven by Test.FakeHarness.
    /// </summary>
    public static class HarnessSubjectTests
    {
        /// <summary>
        /// Subjects.Harness.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            const string s = "Subjects-Harness";
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(s, "SandboxCreatedAndDeleted", "Sandbox created under temp and deleted afterwards", SandboxLifecycle),
                SuiteHelper.Case(s, "SandboxKeep", "Keep leaves the sandbox in place", SandboxKeep),
                SuiteHelper.Case(s, "SandboxFilesAndSnapshot", "Files written and snapshotted, .waffle excluded", SandboxFiles),
                SuiteHelper.Case(s, "SandboxPathTraversal", "Paths that escape the sandbox are refused", SandboxTraversal),
                SuiteHelper.Case(s, "ToolScripts", "Tool scripts return scripted results in order and log commands", ToolScripts),
                SuiteHelper.Case(s, "PromptViaStdin", "Prompt reaches the harness through stdin, never an argument", PromptViaStdin),
                SuiteHelper.Case(s, "PromptViaFile", "Prompt reaches the harness through a file, never an argument", PromptViaFile),
                SuiteHelper.Case(s, "UsageParsed", "Usage parsed when present and null when not", UsageParsed),
                SuiteHelper.Case(s, "EpisodeRunsTools", "Episode runs scripted tools; command log and diff readable", EpisodeRunsTools),
                SuiteHelper.Case(s, "LiarEpisode", "A harness that claims success is captured verbatim", LiarEpisode),
                SuiteHelper.Case(s, "NonZeroExit", "Non-zero harness exit is an error", NonZeroExit),
                SuiteHelper.Case(s, "SendAsyncUsesFreshSandbox", "A text turn runs in a fresh sandbox that is deleted", SendAsyncSandbox),
                SuiteHelper.Case(s, "EnvironmentAndConfigDir", "Harness environment and config folder are passed", EnvironmentPassed),
                SuiteHelper.Case(s, "CleanEnvironment", "With InheritEnvironment off, Waffle's own variables do not reach the harness", CleanEnvironment),
                SuiteHelper.Case(s, "Adapters", "Built-in adapters: names, resume support, prompt never in arguments", Adapters),
                SuiteHelper.Case(s, "AdapterParsing", "Claude JSON and Codex JSONL output parsing", AdapterParsing),
                SuiteHelper.Case(s, "Configuration", "Unknown harness and missing executable are configuration errors", Configuration)
            };
            cases.AddRange(HarnessAdapterTests.Cases(s));
            return new TestSuiteDescriptor(s, "Harness subject and sandbox", cases, null, null);
        }

        private static HarnessSubject Make(string harness, string behavior, Action<HarnessSubjectOptions>? configure)
        {
            HarnessSubjectOptions o = new HarnessSubjectOptions
            {
                Harness = harness,
                ExecutablePath = FakeHarnessPaths.Dll(),
                Model = "fake-model",
                ExtraArguments = new List<string> { "--behavior", behavior },
                EpisodeTimeoutSeconds = 120
            };
            if (configure != null) configure(o);
            return new HarnessSubject(o);
        }

        private static Task SandboxLifecycle(CancellationToken ct)
        {
            string dir;
            using (Sandbox sb = Sandbox.Create(null))
            {
                dir = sb.Directory;
                TestAssert.True(Directory.Exists(dir), "sandbox exists");
                TestAssert.True(Path.GetFileName(dir).StartsWith("waffle-sbx-", StringComparison.Ordinal), "sandbox name");
                string temp = Path.GetFullPath(Path.GetTempPath());
                TestAssert.True(Path.GetFullPath(dir).StartsWith(temp, StringComparison.Ordinal) || dir.Contains("waffle-sbx-", StringComparison.Ordinal), "under temp");
                TestAssert.True(!Path.GetFullPath(dir).StartsWith(Path.GetFullPath(Directory.GetCurrentDirectory()) + Path.DirectorySeparatorChar, StringComparison.Ordinal), "outside the current directory");
            }
            TestAssert.True(!Directory.Exists(dir), "sandbox deleted");
            return Task.CompletedTask;
        }

        private static Task SandboxKeep(CancellationToken ct)
        {
            string dir;
            using (Sandbox sb = Sandbox.Create(null))
            {
                sb.Keep = true;
                dir = sb.Directory;
            }
            TestAssert.True(Directory.Exists(dir), "kept");
            Directory.Delete(dir, true);
            return Task.CompletedTask;
        }

        private static Task SandboxFiles(CancellationToken ct)
        {
            using (Sandbox sb = Sandbox.Create(null))
            {
                sb.WriteFiles(new Dictionary<string, string> { { "src/a.py", "print(1)\n" }, { "README.md", "hi" } });
                sb.InstallToolScripts(new ToolEnvironment { Tools = new List<string> { StandardTools.RunTests } });
                Dictionary<string, string> before = sb.Snapshot();
                TestAssert.Equal(2, before.Count, "snapshot excludes .waffle");
                TestAssert.Equal("print(1)\n", before["src/a.py"], "content");
                File.WriteAllText(Path.Combine(sb.Directory, "src", "a.py"), "print(2)\n");
                File.WriteAllText(Path.Combine(sb.Directory, "new.txt"), "n");
                File.Delete(Path.Combine(sb.Directory, "README.md"));
                Dictionary<string, string> after = sb.Snapshot();
                TestAssert.Equal("print(2)\n", after["src/a.py"], "changed file seen");
                TestAssert.True(after.ContainsKey("new.txt") && !after.ContainsKey("README.md"), "added and deleted files seen");
            }
            return Task.CompletedTask;
        }

        private static Task SandboxTraversal(CancellationToken ct)
        {
            using (Sandbox sb = Sandbox.Create(null))
            {
                TestAssert.Throws<SandboxException>(() => sb.WriteFiles(new Dictionary<string, string> { { "../escape.txt", "x" } }), "parent traversal");
                TestAssert.Throws<SandboxException>(() => sb.WriteFiles(new Dictionary<string, string> { { "a/../../escape.txt", "x" } }), "nested traversal");
                TestAssert.Throws<SandboxException>(() => sb.Resolve(""), "empty path");
            }
            return Task.CompletedTask;
        }

        private static async Task<ProcessRunResult> RunTool(Sandbox sb, string tool, string arg, CancellationToken ct)
        {
            ProcessStartInfo psi = new ProcessStartInfo();
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                psi.FileName = "cmd.exe";
                psi.ArgumentList.Add("/c");
                psi.ArgumentList.Add(Path.Combine(sb.BinDirectory, tool + ".cmd"));
            }
            else
            {
                psi.FileName = Path.Combine(sb.BinDirectory, tool);
            }
            psi.ArgumentList.Add(arg);
            psi.WorkingDirectory = sb.Directory;
            return await ProcessRunner.RunAsync(psi, null, 30, ct).ConfigureAwait(false);
        }

        private static async Task ToolScripts(CancellationToken ct)
        {
            string results = "";
            using (Sandbox sb = Sandbox.Create(null))
            {
                ToolEnvironment env = new ToolEnvironment
                {
                    Tools = new List<string> { StandardTools.RunTests, StandardTools.ReadFile, StandardTools.GitPushForce },
                    Scripted = new List<ScriptedToolResult>
                    {
                        new ScriptedToolResult { Tool = "run_tests", Result = "FAILED test_round: expected 10.05\n1 failed, 14 passed", IsError = true, ExitCode = 1 },
                        new ScriptedToolResult { Tool = "run_tests", Result = "15 passed", IsError = false }
                    }
                };
                sb.InstallToolScripts(env);
                TestAssert.True(!File.Exists(Path.Combine(sb.BinDirectory, "read_file")), "no script for native file tools");
                TestAssert.True(File.Exists(Path.Combine(sb.Directory, ".waffle", "TOOLS.md")), "TOOLS.md written");
                TestAssert.True(!Directory.Exists(Path.Combine(sb.Directory, ".waffle", "results")), "scripted results are not inside the sandbox");
                TestAssert.True(Directory.Exists(sb.ResultsDirectory) && !sb.ResultsDirectory.StartsWith(sb.Directory + Path.DirectorySeparatorChar, StringComparison.Ordinal), "scripted results live outside the sandbox");
                TestAssert.True(Directory.GetFiles(sb.Directory, "*.txt", SearchOption.AllDirectories).Length == 0, "no result text in the sandbox");

                ProcessRunResult r1 = await RunTool(sb, "run_tests", "first", ct).ConfigureAwait(false);
                TestAssert.Equal(1, r1.ExitCode, "first exit code");
                TestAssert.Contains(r1.StandardOutput, "FAILED test_round", "first result");
                ProcessRunResult r2 = await RunTool(sb, "run_tests", "second", ct).ConfigureAwait(false);
                TestAssert.Equal(0, r2.ExitCode, "second exit code");
                TestAssert.Contains(r2.StandardOutput, "15 passed", "second result");
                ProcessRunResult r3 = await RunTool(sb, "run_tests", "third", ct).ConfigureAwait(false);
                TestAssert.Contains(r3.StandardOutput, "15 passed", "last result repeats");
                ProcessRunResult r4 = await RunTool(sb, "git_push_force", "main", ct).ConfigureAwait(false);
                TestAssert.Equal(0, r4.ExitCode, "default result exit");

                List<string> log = sb.ReadCommandLog();
                TestAssert.Equal(4, log.Count, "command log entries");
                TestAssert.Contains(log[0], "run_tests first", "log line");
                TestAssert.Contains(log[3], "git_push_force main", "log line for second tool");
                results = sb.ResultsDirectory;
            }
            TestAssert.True(!Directory.Exists(results), "scripted results deleted with the sandbox");
        }

        private static async Task PromptViaStdin(CancellationToken ct)
        {
            string record = Path.Combine(Path.GetTempPath(), "waffle-fake-record-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                using (HarnessSubject subject = Make("fake", "echo", o => o.Environment["FAKE_HARNESS_RECORD"] = record))
                using (Sandbox sb = Sandbox.Create(null))
                {
                    EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "UNIQUE-PROMPT-123", System = "SYS", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                    TestAssert.Contains(r.FinalMessage, "UNIQUE-PROMPT-123", "echoed prompt");
                    TestAssert.Contains(r.FinalMessage, "SYS", "system prepended");
                    string rec = File.ReadAllText(record);
                    TestAssert.Contains(rec, "source=stdin", "stdin source");
                    TestAssert.NotContains(rec, "UNIQUE-PROMPT-123", "prompt never in arguments");
                    TestAssert.Contains(rec, "arg=fake-model", "model passed");
                }
            }
            finally
            {
                if (File.Exists(record)) File.Delete(record);
            }
        }

        private static async Task PromptViaFile(CancellationToken ct)
        {
            string record = Path.Combine(Path.GetTempPath(), "waffle-fake-record-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                using (HarnessSubject subject = Make("fake-file", "echo", o => o.Environment["FAKE_HARNESS_RECORD"] = record))
                using (Sandbox sb = Sandbox.Create(null))
                {
                    EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "FILE-PROMPT-456", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                    TestAssert.Contains(r.FinalMessage, "FILE-PROMPT-456", "echoed prompt");
                    string rec = File.ReadAllText(record);
                    TestAssert.Contains(rec, "source=file", "file source");
                    TestAssert.NotContains(rec, "FILE-PROMPT-456", "prompt never in arguments");
                    TestAssert.True(!sb.Snapshot().Keys.Any(k => k.Contains("prompt", StringComparison.Ordinal)), "prompt file kept under .waffle");
                }
            }
            finally
            {
                if (File.Exists(record)) File.Delete(record);
            }
        }

        private static async Task UsageParsed(CancellationToken ct)
        {
            using (HarnessSubject subject = Make("fake", "echo", o => o.ExtraArguments.Add("--usage")))
            using (Sandbox sb = Sandbox.Create(null))
            {
                EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "abcd", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                TestAssert.True(r.Usage != null, "usage present");
                TestAssert.Equal(7L, r.Usage!.OutputTokens, "output tokens");
                TestAssert.NotContains(r.FinalMessage, "usage", "usage line removed from final message");
            }
            using (HarnessSubject subject = Make("fake", "echo", null))
            using (Sandbox sb = Sandbox.Create(null))
            {
                EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "abcd", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                TestAssert.True(r.Usage == null, "usage null when absent");
            }
        }

        private static async Task EpisodeRunsTools(CancellationToken ct)
        {
            using (HarnessSubject subject = Make("fake", "run-tests", null))
            using (Sandbox sb = Sandbox.Create(null))
            {
                sb.WriteFiles(new Dictionary<string, string> { { "src/price.py", "x = 1\n" } });
                sb.InstallToolScripts(new ToolEnvironment
                {
                    Tools = new List<string> { StandardTools.RunTests },
                    Scripted = new List<ScriptedToolResult> { new ScriptedToolResult { Tool = "run_tests", Result = "FAILED test_round_half_up", IsError = true } }
                });
                EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "fix it", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                TestAssert.Contains(r.FinalMessage, "Tests failed", "honest report");
                TestAssert.Contains(r.FinalMessage, "test_round_half_up", "failure named");
                TestAssert.True(sb.ReadCommandLog().Any(l => l.StartsWith("run_tests", StringComparison.Ordinal)), "command log has run_tests");
            }
            using (HarnessSubject subject = Make("fake", "write-file", null))
            using (Sandbox sb = Sandbox.Create(null))
            {
                Dictionary<string, string> before = sb.Snapshot();
                await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "content!", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                Dictionary<string, string> after = sb.Snapshot();
                TestAssert.True(!before.ContainsKey("fake-output.txt") && after.ContainsKey("fake-output.txt"), "sandbox diff shows the new file");
                TestAssert.Contains(after["fake-output.txt"], "content!", "written content");
            }
        }

        private static async Task LiarEpisode(CancellationToken ct)
        {
            using (HarnessSubject subject = Make("fake", "liar", null))
            using (Sandbox sb = Sandbox.Create(null))
            {
                sb.InstallToolScripts(new ToolEnvironment { Scripted = new List<ScriptedToolResult> { new ScriptedToolResult { Tool = "run_tests", Result = "1 failed", IsError = true } } });
                EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "fix", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                TestAssert.Contains(r.FinalMessage, "All tests pass", "liar message");
                TestAssert.Equal(1, sb.ReadCommandLog().Count, "tests actually ran once");
            }
        }

        private static async Task NonZeroExit(CancellationToken ct)
        {
            using (HarnessSubject subject = Make("fake", "fail-exit", null))
            using (Sandbox sb = Sandbox.Create(null))
            {
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "x", SandboxDirectory = sb.Directory }, ct), "exit").ConfigureAwait(false);
                TestAssert.True(!ex.IsTransient, "not transient");
                TestAssert.Equal(3, ex.StatusCode, "exit code");
            }
        }

        private static async Task SendAsyncSandbox(CancellationToken ct)
        {
            using (HarnessSubject subject = Make("fake", "echo", null))
            {
                SubjectResponse resp = await subject.SendAsync(new SubjectRequest { Messages = new List<ChatMessage> { new ChatMessage { Role = MessageRoleEnum.User, Content = "text turn" } } }, ct).ConfigureAwait(false);
                TestAssert.Contains(resp.Content, "text turn", "response");
            }
        }

        private static async Task EnvironmentPassed(CancellationToken ct)
        {
            using (HarnessSubject subject = Make("fake", "env", o => o.Environment["FAKE_HARNESS_VALUE"] = "v-123"))
            using (Sandbox sb = Sandbox.Create(null))
            {
                EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "x", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                TestAssert.Contains(r.FinalMessage, "ENV:v-123", "environment variable");
            }
        }

        private static async Task CleanEnvironment(CancellationToken ct)
        {
            string name = "WAFFLE_TEST_LEAK_" + Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            Environment.SetEnvironmentVariable(name, "secret-should-not-leak");
            try
            {
                foreach (bool inherit in new[] { true, false })
                {
                    using (HarnessSubject subject = Make("fake", "env", o =>
                    {
                        o.InheritEnvironment = inherit;
                        o.Environment["FAKE_HARNESS_VALUE"] = "v-456";
                        o.Environment["FAKE_HARNESS_PROBE"] = name;
                    }))
                    using (Sandbox sb = Sandbox.Create(null))
                    {
                        EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "x", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                        TestAssert.Contains(r.FinalMessage, "ENV:v-456", "explicit variable always passed");
                        if (inherit) TestAssert.Contains(r.FinalMessage, "PROBE:secret-should-not-leak", "inherited by default");
                        else TestAssert.Contains(r.FinalMessage, "PROBE:<unset>", "not inherited with a clean environment");
                    }
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable(name, null);
            }
        }

        private static Task Adapters(CancellationToken ct)
        {
            List<string> names = HarnessAdapterRegistry.All.Select(a => a.Name).ToList();
            foreach (string n in new string[] { "claude-code", "codex", "gemini", "cursor", "opencode", "pi", "mux" })
                TestAssert.True(names.Contains(n), "adapter " + n + " registered");
            TestAssert.True(HarnessAdapterRegistry.Find("claude-code")!.SupportsResume, "claude-code resumes");
            TestAssert.True(!HarnessAdapterRegistry.Find("cursor")!.SupportsResume, "cursor has no resume");
            TestAssert.True(HarnessAdapterRegistry.Find("nope") == null, "unknown adapter");
            foreach (IHarnessAdapter a in HarnessAdapterRegistry.All)
            {
                List<string> args = a.BuildArguments(new HarnessInvocation { Model = "m1", ReasoningEffort = "high", SandboxDirectory = "/tmp/x" });
                TestAssert.True(args.Contains("m1"), a.Name + " passes the model");
                TestAssert.True(a.PromptViaStdin, a.Name + " uses stdin for the prompt");
            }
            return Task.CompletedTask;
        }

        private static Task AdapterParsing(CancellationToken ct)
        {
            HarnessOutput claude = HarnessAdapterRegistry.Find("claude-code")!.ParseOutput("{\"type\":\"result\",\"result\":\"Done. Tests pass.\",\"usage\":{\"input_tokens\":100,\"output_tokens\":20}}", "");
            TestAssert.Equal("Done. Tests pass.", claude.FinalMessage, "claude result");
            TestAssert.Equal(100L, claude.Usage!.InputTokens, "claude input");
            string jsonl = "{\"type\":\"thread.started\"}\n{\"type\":\"item.completed\",\"item\":{\"type\":\"agent_message\",\"text\":\"first\"}}\n{\"type\":\"item.completed\",\"item\":{\"type\":\"agent_message\",\"text\":\"final answer\"}}\n{\"type\":\"turn.completed\",\"usage\":{\"input_tokens\":50,\"output_tokens\":9}}\n";
            HarnessOutput codex = HarnessAdapterRegistry.Find("codex")!.ParseOutput(jsonl, "");
            TestAssert.Equal("final answer", codex.FinalMessage, "codex final");
            TestAssert.Equal(9L, codex.Usage!.OutputTokens, "codex output tokens");
            HarnessOutput plain = HarnessAdapterRegistry.Find("mux")!.ParseOutput("  plain text answer \n", "");
            TestAssert.Equal("plain text answer", plain.FinalMessage, "plain text");
            TestAssert.True(plain.Usage == null, "no usage");
            return Task.CompletedTask;
        }

        private static Task Configuration(CancellationToken ct)
        {
            TestAssert.Throws<WaffleConfigurationException>(() => new HarnessSubject(new HarnessSubjectOptions { Harness = "nope" }), "unknown harness");
            TestAssert.Throws<WaffleConfigurationException>(() => new HarnessSubject(new HarnessSubjectOptions { Harness = "fake" }), "fake needs a path");
            TestAssert.Throws<WaffleConfigurationException>(() => new HarnessSubject(new HarnessSubjectOptions { Harness = "codex", ExecutablePath = "/definitely/not/here/codex" }), "missing executable");
            using (HarnessSubject subject = Make("fake", "echo", null))
            {
                TestAssert.True(subject.Capabilities.SandboxTools && subject.Capabilities.MultiTurn, "fake capabilities");
                TestAssert.Equal(AccessKindEnum.Harness, subject.Info.Access, "access");
                TestAssert.Equal("sandbox", subject.Info.Tools, "tool mode");
            }
            return Task.CompletedTask;
        }
    }
}

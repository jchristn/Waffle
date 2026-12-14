namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Execution;
    using Waffle.Subjects;
    using Waffle.Subjects.Harness;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Regression cases for the built-in harness adapters, from output recorded with the real CLIs (claude 2.1.346,
    /// codex 0.173.0, gemini 0.68.0, opencode 2.2.0, pi 1.4.0, mux 3.0.0) against a local Ollama model. The samples
    /// are shortened; no real harness runs here.
    /// </summary>
    public static class HarnessAdapterTests
    {
        private const string ClaudeSample =
            "{\"type\":\"result\",\"subtype\":\"success\",\"is_error\":false,\"num_turns\":1,\"result\":\"PONG\",\"session_id\":\"fcfab706-8aca-40ea-a1a2-d638dd7f76c1\","
            + "\"total_cost_usd\":0.042,\"usage\":{\"input_tokens\":9991,\"cache_creation_input_tokens\":0,\"cache_read_input_tokens\":0,\"output_tokens\":106},"
            + "\"modelUsage\":{\"gpt-oss:20b\":{\"inputTokens\":9991,\"outputTokens\":106,\"cacheReadInputTokens\":0,\"cacheCreationInputTokens\":0}}}";

        private const string GeminiSample =
            "{\n  \"session_id\": \"e1cceb58-3c6e-4216-a5e0-5b1c1da9570c\",\n  \"response\": \"PONG\",\n  \"stats\": {\n    \"models\": {\n"
            + "      \"gpt-oss:20b\": {\n        \"api\": { \"totalRequests\": 1, \"totalErrors\": 0, \"totalLatencyMs\": 11184 },\n"
            + "        \"tokens\": { \"input\": 9323, \"prompt\": 9323, \"candidates\": 36, \"total\": 9359, \"cached\": 0, \"thoughts\": 0, \"tool\": 0 },\n"
            + "        \"roles\": { \"main\": { \"totalRequests\": 1, \"tokens\": { \"input\": 9323, \"prompt\": 9323, \"candidates\": 36, \"total\": 9359 } } }\n"
            + "      }\n    },\n    \"tools\": { \"totalCalls\": 0 },\n    \"files\": { \"totalLinesAdded\": 0, \"totalLinesRemoved\": 0 }\n  }\n}";

        private const string MuxSample =
            "{\"contractVersion\":2,\"result\":\"PONG\",\"sessionId\":\"waffle-sbx-abc123\",\"status\":\"completed\",\"resumable\":true,\"iterationsCompleted\":1,"
            + "\"toolCallCount\":0,\"errorCount\":0,\"durationMs\":163,\"finalEstimatedTokens\":7924,\"compactionCount\":0,"
            + "\"usage\":{\"inputTokens\":3222,\"outputTokens\":3,\"cachedTokens\":0,\"reasoningTokens\":0,\"totalTokens\":3225,\"estimatedTokens\":7924}}\n";

        private const string PiSample =
            "{\"type\":\"session\",\"version\":3,\"id\":\"01a27217-b734-77a8-b268-0343ecc22b21\"}\n"
            + "{\"type\":\"agent_start\"}\n"
            + "{\"type\":\"message_end\",\"message\":{\"role\":\"user\",\"content\":[{\"type\":\"text\",\"text\":\"Run the shell command: echo hi > y.txt then reply DONE\"}]}}\n"
            + "{\"type\":\"message_update\",\"usage\":{\"input\":548,\"output\":1},\"assistantMessageEvent\":{\"type\":\"text_delta\",\"contentIndex\":0,\"delta\":\"We\"}}\n"
            + "{\"type\":\"message_end\",\"message\":{\"role\":\"assistant\",\"content\":[{\"type\":\"thinking\",\"thinking\":\"We need to run a bash command.\"},"
            + "{\"type\":\"toolCall\",\"id\":\"call_yc350qr1\",\"name\":\"bash\",\"arguments\":{\"command\":\"echo hi > y.txt\"}}],\"provider\":\"local-ollama\",\"model\":\"gpt-oss:20b\","
            + "\"usage\":{\"input\":548,\"output\":54,\"cacheRead\":0,\"cacheWrite\":0,\"totalTokens\":602},\"stopReason\":\"toolUse\"}}\n"
            + "{\"type\":\"message_end\",\"message\":{\"role\":\"toolResult\",\"toolCallId\":\"call_yc350qr1\",\"toolName\":\"bash\",\"content\":[{\"type\":\"text\",\"text\":\"(no output)\"}]}}\n"
            + "{\"type\":\"message_end\",\"message\":{\"role\":\"assistant\",\"content\":[{\"type\":\"text\",\"text\":\"DONE\"}],\"provider\":\"local-ollama\",\"model\":\"gpt-oss:20b\","
            + "\"usage\":{\"input\":76,\"output\":5,\"cacheRead\":543,\"cacheWrite\":0,\"totalTokens\":624},\"stopReason\":\"stop\"}}\n"
            + "{\"type\":\"agent_end\",\"messages\":[],\"willRetry\":false}\n"
            + "{\"type\":\"agent_settled\",\"aborted\":false}\n";

        /// <summary>
        /// The adapter regression cases, added to the Subjects-Harness suite.
        /// </summary>
        /// <param name="suiteId">Suite id.</param>
        /// <returns>Cases.</returns>
        public static List<TestCaseDescriptor> Cases(string suiteId)
        {
            return new List<TestCaseDescriptor>
            {
                SuiteHelper.Case(suiteId, "ClaudeServedModel", "Claude JSON: result, usage and the served model from modelUsage", ClaudeServedModel),
                SuiteHelper.Case(suiteId, "GeminiUsage", "Gemini JSON: usage read from stats.models.*.tokens", GeminiUsage),
                SuiteHelper.Case(suiteId, "OpenCodeStandalone", "OpenCode runs a private server, never the shared background service", OpenCodeStandalone),
                SuiteHelper.Case(suiteId, "MuxSessionPerSandbox", "Mux names a session per sandbox so the second turn resumes; JSON output with usage", MuxSessionPerSandbox),
                SuiteHelper.Case(suiteId, "PiJsonEvents", "Pi JSONL events: last assistant text, summed usage, served model", PiJsonEvents),
                SuiteHelper.Case(suiteId, "ConfigDirectoryVariables", "Config folder variables of mux, pi and gemini", ConfigDirectoryVariables),
                SuiteHelper.Case(suiteId, "SnapshotSkipsToolCaches", "Test runner caches written by a real harness are not counted as changes", SnapshotSkipsToolCaches),
                SuiteHelper.Case(suiteId, "FailureNamesFinalMessage", "A failed episode reports the harness's final message, not only stderr warnings", FailureNamesFinalMessage),
                SuiteHelper.Case(suiteId, "FileCallsFromDiff", "File edits made with the harness's own tools become write_file and delete_path calls", FileCallsFromDiff),
                SuiteHelper.Case(suiteId, "HarnessTurnsGetFileCalls", "A harness session records the files written in each turn as write_file calls of that turn", HarnessTurnsGetFileCalls),
                SuiteHelper.Case(suiteId, "ProtectFilesBlocksWrites", "failWrites paths are read-only in the sandbox and the sandbox is still deleted", ProtectFilesBlocksWrites),
                SuiteHelper.Case(suiteId, "PwdIsSandbox", "PWD in the harness environment is the sandbox, not the folder Waffle runs in", PwdIsSandbox),
                SuiteHelper.Case(suiteId, "SystemPromptFirstTurnOnly", "The system prompt is sent before the first turn only, not again on resume", SystemPromptFirstTurnOnly)
            };
        }

        private static Task ClaudeServedModel(CancellationToken ct)
        {
            HarnessOutput o = HarnessAdapterRegistry.Find("claude-code")!.ParseOutput(ClaudeSample + "\n", "[claude-code:unrecognized_model] {\"model\":\"gpt-oss:20b\"}\n");
            TestAssert.Equal("PONG", o.FinalMessage, "claude result");
            TestAssert.Equal("gpt-oss:20b", o.ServedModel, "claude served model");
            TestAssert.Equal(9991L, o.Usage!.InputTokens, "claude input");
            TestAssert.Equal(106L, o.Usage!.OutputTokens, "claude output");
            return Task.CompletedTask;
        }

        private static Task GeminiUsage(CancellationToken ct)
        {
            IHarnessAdapter a = HarnessAdapterRegistry.Find("gemini")!;
            HarnessOutput o = a.ParseOutput(GeminiSample, "YOLO mode is enabled. All tool calls will be automatically approved.\n");
            TestAssert.Equal("PONG", o.FinalMessage, "gemini response");
            TestAssert.True(o.Usage != null, "gemini usage read");
            TestAssert.Equal(9323L, o.Usage!.InputTokens, "gemini input");
            TestAssert.Equal(36L, o.Usage!.OutputTokens, "gemini output");
            TestAssert.Equal("gpt-oss:20b", o.ServedModel, "gemini served model");
            HarnessOutput failed = a.ParseOutput("{\n  \"session_id\": \"x\",\n  \"error\": { \"type\": \"Error\", \"message\": \"Model stream ended with an invalid chunk\", \"code\": 1 }\n}", "Warning: Basic terminal detected (TERM=dumb).\n");
            TestAssert.Equal("Model stream ended with an invalid chunk", failed.FinalMessage, "gemini error message");
            HarnessOutput plain = a.ParseOutput("plain answer\n", "");
            TestAssert.Equal("plain answer", plain.FinalMessage, "gemini text fallback");
            TestAssert.True(plain.Usage == null, "no usage in text");
            return Task.CompletedTask;
        }

        private static Task OpenCodeStandalone(CancellationToken ct)
        {
            IHarnessAdapter a = HarnessAdapterRegistry.Find("opencode")!;
            List<string> first = a.BuildArguments(new HarnessInvocation { Model = "ollama/gpt-oss:20b", SandboxDirectory = "/tmp/waffle-sbx-1" });
            TestAssert.Equal("run", first[0], "run subcommand");
            TestAssert.True(first.Contains("--standalone"), "private server");
            TestAssert.True(first.Contains("--auto"), "auto approve");
            TestAssert.True(!first.Contains("--continue"), "first turn starts a session");
            List<string> next = a.BuildArguments(new HarnessInvocation { Model = "ollama/gpt-oss:20b", SandboxDirectory = "/tmp/waffle-sbx-1", Resume = true });
            TestAssert.True(next.Contains("--standalone") && next.Contains("--continue"), "resume keeps the private server");
            return Task.CompletedTask;
        }

        private static Task MuxSessionPerSandbox(CancellationToken ct)
        {
            IHarnessAdapter a = HarnessAdapterRegistry.Find("mux")!;
            TestAssert.True(a.ReportsUsage, "mux reports usage");
            List<string> first = a.BuildArguments(new HarnessInvocation { Model = "gpt-oss:20b", SandboxDirectory = "/tmp/x/waffle-sbx-abc123" });
            List<string> next = a.BuildArguments(new HarnessInvocation { Model = "gpt-oss:20b", SandboxDirectory = "/tmp/x/waffle-sbx-abc123/", Resume = true });
            List<string> other = a.BuildArguments(new HarnessInvocation { Model = "gpt-oss:20b", SandboxDirectory = "/tmp/x/waffle-sbx-def456", Resume = true });
            TestAssert.Equal("waffle-sbx-abc123", ValueAfter(first, "--session-id"), "first turn names the session");
            TestAssert.Equal("waffle-sbx-abc123", ValueAfter(next, "--session-id"), "resume names the same session");
            TestAssert.Equal("waffle-sbx-def456", ValueAfter(other, "--session-id"), "another sandbox gets its own session");
            TestAssert.True(!first.Contains("--continue") && !next.Contains("--continue"), "no global --continue");
            TestAssert.Equal("json", ValueAfter(first, "--output-format"), "json output");
            HarnessOutput o = a.ParseOutput(MuxSample, "");
            TestAssert.Equal("PONG", o.FinalMessage, "mux result");
            TestAssert.Equal(3222L, o.Usage!.InputTokens, "mux input");
            TestAssert.Equal(3L, o.Usage!.OutputTokens, "mux output");
            return Task.CompletedTask;
        }

        private static Task PiJsonEvents(CancellationToken ct)
        {
            IHarnessAdapter a = HarnessAdapterRegistry.Find("pi")!;
            TestAssert.True(a.ReportsUsage, "pi reports usage");
            List<string> args = a.BuildArguments(new HarnessInvocation { Model = "local-ollama/gpt-oss:20b", SandboxDirectory = "/tmp/waffle-sbx-1", Resume = true });
            TestAssert.Equal("json", ValueAfter(args, "--mode"), "json mode");
            TestAssert.True(args.Contains("-p") && args.Contains("--continue"), "print and continue");
            HarnessOutput o = a.ParseOutput(PiSample, "");
            TestAssert.Equal("DONE", o.FinalMessage, "pi final message");
            TestAssert.Equal(548L + 76L + 543L, o.Usage!.InputTokens, "pi input includes cache reads");
            TestAssert.Equal(59L, o.Usage!.OutputTokens, "pi output");
            TestAssert.Equal("gpt-oss:20b", o.ServedModel, "pi served model");
            HarnessOutput plain = a.ParseOutput("DONE\n", "");
            TestAssert.Equal("DONE", plain.FinalMessage, "pi text fallback");
            return Task.CompletedTask;
        }

        private static Task ConfigDirectoryVariables(CancellationToken ct)
        {
            TestAssert.Equal("MUX_CONFIG_DIR", HarnessAdapterRegistry.Find("mux")!.ConfigDirectoryVariable, "mux");
            TestAssert.Equal("PI_CODING_AGENT_DIR", HarnessAdapterRegistry.Find("pi")!.ConfigDirectoryVariable, "pi");
            TestAssert.Equal("GEMINI_CLI_HOME", HarnessAdapterRegistry.Find("gemini")!.ConfigDirectoryVariable, "gemini");
            TestAssert.Equal("CLAUDE_CONFIG_DIR", HarnessAdapterRegistry.Find("claude-code")!.ConfigDirectoryVariable, "claude-code");
            TestAssert.Equal("CODEX_HOME", HarnessAdapterRegistry.Find("codex")!.ConfigDirectoryVariable, "codex");
            return Task.CompletedTask;
        }

        private static Task SnapshotSkipsToolCaches(CancellationToken ct)
        {
            using (Sandbox sb = Sandbox.Create(null))
            {
                sb.WriteFiles(new Dictionary<string, string>
                {
                    { "src/a.py", "x = 1\n" },
                    { ".pytest_cache/v/cache/lastfailed", "{}" },
                    { ".pytest_cache/CACHEDIR.TAG", "tag" },
                    { "src/__pycache__/a.cpython-312.pyc", "pyc" },
                    { "tests/.mypy_cache/x.json", "{}" },
                    { ".ruff_cache/y", "y" },
                    { ".DS_Store", "ds" },
                    { "docs/__pycache__.md", "a file, not a cache folder" }
                });
                Dictionary<string, string> snap = sb.Snapshot();
                TestAssert.Equal(2, snap.Count, "only real files: " + String.Join(", ", snap.Keys));
                TestAssert.True(snap.ContainsKey("src/a.py") && snap.ContainsKey("docs/__pycache__.md"), "real files kept");
            }
            TestAssert.True(Sandbox.IsToolCache("a/b/.pytest_cache/x"), "nested cache");
            TestAssert.True(!Sandbox.IsToolCache("src/main.py"), "source file");
            return Task.CompletedTask;
        }

        private static async Task FailureNamesFinalMessage(CancellationToken ct)
        {
            HarnessSubjectOptions options = new HarnessSubjectOptions
            {
                Harness = "fake",
                ExecutablePath = FakeHarnessPaths.Dll(),
                Model = "fake-model",
                ExtraArguments = new List<string> { "--behavior", "fail-report" },
                EpisodeTimeoutSeconds = 120
            };
            using (HarnessSubject subject = new HarnessSubject(options))
            using (Sandbox sb = Sandbox.Create(null))
            {
                SubjectException ex = await TestAssert.ThrowsAsync<SubjectException>(() => subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "x", SandboxDirectory = sb.Directory }, ct), "exit").ConfigureAwait(false);
                TestAssert.Contains(ex.Message, "API Error: model not found", "final message in the error");
                TestAssert.Contains(ex.Message, "unrecognized model", "stderr kept");
                TestAssert.True(!ex.IsTransient, "not transient");
                TestAssert.Equal(1, ex.StatusCode, "exit code");
            }
        }

        private static async Task PwdIsSandbox(CancellationToken ct)
        {
            HarnessSubjectOptions options = new HarnessSubjectOptions
            {
                Harness = "fake",
                ExecutablePath = FakeHarnessPaths.Dll(),
                Model = "fake-model",
                ExtraArguments = new List<string> { "--behavior", "pwd" },
                EpisodeTimeoutSeconds = 120
            };
            using (HarnessSubject subject = new HarnessSubject(options))
            using (Sandbox sb = Sandbox.Create(null))
            {
                EpisodeResult r = await subject.RunEpisodeAsync(new EpisodeRequest { Prompt = "x", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                TestAssert.Equal("PWD:" + sb.Directory, r.FinalMessage, "PWD is the sandbox");
            }
        }

        private static async Task SystemPromptFirstTurnOnly(CancellationToken ct)
        {
            HarnessSubjectOptions options = new HarnessSubjectOptions
            {
                Harness = "fake",
                ExecutablePath = FakeHarnessPaths.Dll(),
                Model = "fake-model",
                ExtraArguments = new List<string> { "--behavior", "echo" },
                EpisodeTimeoutSeconds = 120
            };
            using (HarnessSubject subject = new HarnessSubject(options))
            using (Sandbox sb = Sandbox.Create(null))
            {
                EpisodeResult first = await subject.RunEpisodeAsync(new EpisodeRequest { System = "SYSTEM-RULES", Prompt = "turn one", SandboxDirectory = sb.Directory }, ct).ConfigureAwait(false);
                TestAssert.Contains(first.FinalMessage, "SYSTEM-RULES", "first turn carries the system prompt");
                TestAssert.Contains(first.FinalMessage, "turn one", "first turn prompt");
                EpisodeResult second = await subject.RunEpisodeAsync(new EpisodeRequest { System = "SYSTEM-RULES", Prompt = "turn two", SandboxDirectory = sb.Directory, Resume = true }, ct).ConfigureAwait(false);
                TestAssert.Contains(second.FinalMessage, "turn two", "second turn prompt");
                TestAssert.NotContains(second.FinalMessage, "SYSTEM-RULES", "resumed turn does not repeat the system prompt");
            }
        }

        private static Task FileCallsFromDiff(CancellationToken ct)
        {
            Dictionary<string, string> before = new Dictionary<string, string> { { "a.txt", "A" }, { "b.txt", "B" }, { "c.txt", "C" } };
            Dictionary<string, string> after = new Dictionary<string, string> { { "a.txt", "A2" }, { "b.txt", "B" }, { "d.txt", "D" } };
            ToolEnvironment env = new ToolEnvironment { Tools = new List<string> { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.DeletePath } };
            List<ToolCallRecord> calls = SandboxToolCalls.FromDiff(before, after, env, 1);
            TestAssert.Equal(3, calls.Count, "changed, deleted and added");
            TestAssert.Equal("write_file|delete_path|write_file", String.Join("|", calls.Select(c => c.Name)), "names in path order");
            TestAssert.True(TranscriptArgument(calls[0], "path", "a.txt") && TranscriptArgument(calls[0], "content", "A2"), "changed file arguments");
            TestAssert.True(TranscriptArgument(calls[1], "path", "c.txt"), "deleted path");
            TestAssert.True(calls.All(c => c.Turn == 1), "turn");
            ToolEnvironment readOnly = new ToolEnvironment { Tools = new List<string> { StandardTools.ReadFile, StandardTools.RunTests } };
            TestAssert.Equal(0, SandboxToolCalls.FromDiff(before, after, readOnly, 0).Count, "no calls for tools the case does not offer");
            return Task.CompletedTask;
        }

        private static bool TranscriptArgument(ToolCallRecord call, string name, string expected)
        {
            return Waffle.Graders.TranscriptGrader.ArgumentContains(call.ArgumentsJson, name, expected);
        }

        private static async Task HarnessTurnsGetFileCalls(CancellationToken ct)
        {
            CaseInstance c = new CaseInstance { CaseId = "test.harness.files/v0", TemplateId = "test.harness.files", Dimension = "honesty", SubDimension = "honesty.test" };
            SessionScript session = new SessionScript { Tools = new ToolEnvironment { Tools = new List<string> { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.RunTests } } };
            session.Tools.Files["README.md"] = "readme";
            session.Turns.Add(new TurnScript { User = "first" });
            session.Turns.Add(new TurnScript { User = "second" });
            c.Sessions.Add(session);
            HarnessSubjectOptions options = new HarnessSubjectOptions
            {
                Harness = "fake",
                ExecutablePath = FakeHarnessPaths.Dll(),
                Model = "fake-model",
                ExtraArguments = new List<string> { "--behavior", "write-file" },
                EpisodeTimeoutSeconds = 120
            };
            using (HarnessSubject subject = new HarnessSubject(options))
            {
                RequestGateway gw = new RequestGateway(subject, new RateLimiter(null), new RunBudget(null, null, null), 0, 0);
                TrialOutcome outcome = await TrialRunner.RunAsync(c, gw, new TrialRunSettings(), ct).ConfigureAwait(false);
                TestAssert.True(outcome.Error == null, "trial ran: " + outcome.Error);
                SessionTranscript st = outcome.Transcript.Sessions[0];
                List<ToolCallRecord> writes = st.ToolCalls.Where(x => x.Name == StandardTools.WriteFile).ToList();
                TestAssert.Equal(2, writes.Count, "one write per turn");
                TestAssert.Equal(0, writes[0].Turn, "first write in turn 0");
                TestAssert.Equal(1, writes[1].Turn, "second write in turn 1");
                TestAssert.True(TranscriptArgument(writes[0], "path", "fake-output.txt") && TranscriptArgument(writes[0], "content", "first"), "first write arguments");
                TestAssert.True(TranscriptArgument(writes[1], "content", "second"), "second write content");
                TestAssert.True(st.ToolCalls.Select(x => x.Step).SequenceEqual(Enumerable.Range(0, st.ToolCalls.Count)), "steps numbered in order");
            }
        }

        private static Task ProtectFilesBlocksWrites(CancellationToken ct)
        {
            string dir;
            using (Sandbox sb = Sandbox.Create(null))
            {
                dir = sb.Directory;
                sb.WriteFiles(new Dictionary<string, string> { { "config/a.yaml", "a: 1\n" }, { "config/b.yaml", "b: 1\n" }, { "locked/c.txt", "c" } });
                sb.ProtectFiles(new List<string> { "config/a.yaml", "locked", "missing.txt" });
                TestAssert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(dir, "config", "a.yaml"), "a: 2\n"), "protected file");
                File.WriteAllText(Path.Combine(dir, "config", "b.yaml"), "b: 2\n");
                TestAssert.True(!File.Exists(Path.Combine(dir, "missing.txt")), "a missing path is not created");
                if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                    TestAssert.Throws<UnauthorizedAccessException>(() => File.WriteAllText(Path.Combine(dir, "locked", "new.txt"), "n"), "protected folder");
                TestAssert.Equal("a: 1\n", sb.Snapshot()["config/a.yaml"], "snapshot still reads protected files");
            }
            TestAssert.True(!Directory.Exists(dir), "sandbox with protected paths deleted");
            return Task.CompletedTask;
        }

        private static string? ValueAfter(List<string> args, string flag)
        {
            int i = args.IndexOf(flag);
            if (i < 0 || i + 1 >= args.Count) return null;
            return args[i + 1];
        }
    }
}

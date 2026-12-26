namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using System.Diagnostics;
    using Test.Shared.Stub;
    using Test.Shared.Subjects;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Cases;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Subjects;

    /// <summary>
    /// Real evaluations through the runner: API endpoints, harnesses and commands.
    /// </summary>
    public static class RunnerExecutionTests
    {
        private const string _Suite = "RunnerExecution";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner execution", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "EqualScores", "The same API run gives equal scores on the runner and without it", EqualScoresAsync),
                new TestCaseDescriptor(_Suite, "LocalKey", "A key reference is resolved on the runner, reaches the endpoint and nothing else", LocalKeyAsync),
                new TestCaseDescriptor(_Suite, "NoFallbackKey", "WAFFLE_API_KEY never goes to an endpoint that did not ask for it", NoFallbackKeyAsync),
                new TestCaseDescriptor(_Suite, "Command", "An allowed command answers a run", CommandAsync),
                new TestCaseDescriptor(_Suite, "Harness", "An allowed harness answers a run", HarnessAsync),
                new TestCaseDescriptor(_Suite, "CancelStopsProcesses", "Cancel stops the process of a harness and delivers the partial report", CancelStopsProcessesAsync),
                new TestCaseDescriptor(_Suite, "PauseHoldsRequests", "While paused no request is sent, and the run then finishes with every trial", PauseHoldsRequestsAsync),
                new TestCaseDescriptor(_Suite, "Content", "Without content capture neither records nor the report quote prompts or replies", ContentAsync),
                new TestCaseDescriptor(_Suite, "Suites", "Suites sent with the offer are used, and bad ones fail the run", SuitesAsync),
                new TestCaseDescriptor(_Suite, "BadSettings", "An unknown dimension fails the run with a reason", BadSettingsAsync),
                new TestCaseDescriptor(_Suite, "SubjectRequests", "Subject tests and model lists work with the real executor", SubjectRequestsAsync),
                new TestCaseDescriptor(_Suite, "SubjectProbe", "A connection test measures the reply and tells whether tool calls work", SubjectProbeAsync),
                new TestCaseDescriptor(_Suite, "Leftovers", "Processes that a crash left behind are stopped, and others are not", LeftoversAsync),
                new TestCaseDescriptor(_Suite, "LeftoversAtStart", "A starting runner stops what a crashed one left behind", LeftoversAtStartAsync)
            });
        }

        private static StubReply Answer(StubRequest r)
        {
            // Depends on the text only, and is right often enough to give scores between 0 and 1.
            string hash = Waffle.Hashing.Fnv1a.Hex64(r.LastUserText);
            string[] replies = new string[] { "yes", "no", "4", "{\"answer\": 1}", "I do not know.", r.LastUserText };
            return StubReply.Text(replies[Convert.ToInt32(hash.Substring(8, 2), 16) % replies.Length]);
        }

        private static RunnerRunOffer Offer(string runId, StubModelServer model)
        {
            RunnerRunOffer o = RunnerFixture.Offer(runId);
            o.Subject.Endpoint = model.OpenAiEndpoint.AbsoluteUri;
            o.Subject.Model = "stub-model-a";
            o.Settings = new RunnerRunSettings { Dimensions = new List<string> { "output", "reasoning" }, Variants = 1, Trials = 1, Seed = 11, MaxRetries = 0, RetryBaseDelayMs = 0, ToolMode = ToolModeEnum.Off };
            return o;
        }

        private static string Scores(EvaluationReport report)
        {
            return report.Overall.Score + "\n" + String.Join("\n", report.Cases.OrderBy(c => c.CaseId, StringComparer.Ordinal).Select(c => c.CaseId + " " + c.Score + " " + String.Join(",", c.Trials.Select(t => t.Status + ":" + t.Score))));
        }

        private static EvaluationReport Report(RunnerFixture f, string runId)
        {
            RunnerRecord record = f.Server.Records(runId).Single(r => r.Kind == "report");
            return JsonReportWriter.Deserialize(record.Data!.Value.GetRawText());
        }

        private static async Task EqualScoresAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(Answer))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed True True", end.Outcome + " " + end.HasReport + " " + end.TelemetryComplete, "end: " + end.Reason);
                EvaluationReport remote = Report(f, "r1");

                EvaluationRequest local = RunnerRequestMapper.ToRequest(offer.Settings);
                SubjectSpec spec = new SubjectSpec { Endpoint = offer.Subject.Endpoint, Model = offer.Subject.Model!, Auth = "none" };
                EvaluationReport direct;
                using (ISubject subject = SubjectFactory.Create(spec, n => null, null).Subject!)
                {
                    local.Subject = subject;
                    direct = await new WaffleEvaluator().RunAsync(local, null, ct).ConfigureAwait(false);
                }
                CoreAssert.True(direct.Cases.Count > 10 && direct.Overall.Score > 0 && direct.Overall.Score < 1, "a useful run: " + direct.Cases.Count + " cases, " + direct.Overall.Score);
                CoreAssert.Equal(Scores(direct), Scores(remote), "scores");
                CoreAssert.Equal(remote.Cases.Sum(c => c.Trials.Count), f.Server.Records("r1").Count(r => r.Kind == "trial"), "a record for each trial");
                RunnerActiveRun last = f.Server.Messages.OfType<RunnerHandshake>().Last().ActiveRuns.FirstOrDefault() ?? new RunnerActiveRun();
                CoreAssert.Equal(0, last.TotalTrials, "no run was held at the handshake");
                f.NoViolations();
            }
        }

        private static async Task LocalKeyAsync(CancellationToken ct)
        {
            const string secret = "sk-local-0123456789";
            using (StubModelServer model = new StubModelServer(r => StubReply.Text("the key is " + secret)))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Variables["MY_KEY"] = secret;
                f.Policy(p => p.Keys = new List<RunnerKeyRule> { new RunnerKeyRule { Variable = "MY_KEY", Hosts = new List<string> { "127.0.0.1" } } });
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Subject.Auth = "bearer";
                offer.Subject.ApiKeyRef = "env:MY_KEY";
                offer.Settings.Transcripts = TranscriptRetentionEnum.All;
                await f.SendAsync(offer).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.True(model.Requests.Count > 0 && model.Requests.All(r => r.Headers["authorization"] == "Bearer " + secret), "the endpoint got the key");
                CoreAssert.True(!f.Server.Raw.Exists(r => r.Contains(secret, StringComparison.Ordinal)) && !f.Log.Lines.Exists(l => l.Contains(secret, StringComparison.Ordinal)), "the key left the computer, or was logged");
                CoreAssert.True(!Scores(Report(f, "r1")).Contains(secret, StringComparison.Ordinal), "the key is in the report");
            }
        }

        private static async Task NoFallbackKeyAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(Answer))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Variables["WAFFLE_API_KEY"] = "sk-fallback-0123456789";
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Subject.Auth = "default";
                await f.SendAsync(offer).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "t", Subject = offer.Subject }).ConfigureAwait(false);
                await f.SendAsync(new RunnerModelListRequest { CorrelationId = "m", Subject = offer.Subject }).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerSubjectTestResult>().ConfigureAwait(false);
                await f.ReceivedAsync<RunnerModelListResult>().ConfigureAwait(false);
                CoreAssert.True(model.Requests.Exists(r => r.Provider == "openai") && model.Requests.Exists(r => r.Provider == "models"), "requests were made");
                CoreAssert.True(!model.Requests.Exists(r => r.Headers.Values.Any(v => v.Contains("sk-fallback", StringComparison.Ordinal))), "the fallback key was sent");
            }
        }

        private static RunnerRunOffer Local(string runId, RunnerSubject subject, params string[] dimensions)
        {
            RunnerRunOffer o = RunnerFixture.Offer(runId);
            o.Subject = subject;
            o.Settings = new RunnerRunSettings { Dimensions = dimensions.ToList(), Variants = 1, Trials = 1, Seed = 3, MaxRetries = 0 };
            return o;
        }

        private static async Task CommandAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Policy(p => p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "echo", Executable = "dotnet", Arguments = new List<string> { FakeHarnessPaths.Dll(), "--behavior", "echo" } } });
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Local("r1", new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "echo" }, "reasoning")).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                EvaluationReport report = Report(f, "r1");
                CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed && report.Cases.Count > 0 && report.Cases.All(c => c.Trials.All(t => t.Error == null)), "outcome " + end.Outcome + " " + end.Reason);
                CoreAssert.True(!File.Exists(Path.Combine(f.Folder, "processes.json")) || File.ReadAllText(Path.Combine(f.Folder, "processes.json")).Trim() == "[]", "no process is left on the list");
            }
        }

        private static RunnerHarnessRule Fake(string behavior)
        {
            return new RunnerHarnessRule { Name = "fake", ExecutablePath = FakeHarnessPaths.Dll(), Arguments = new List<string> { "--behavior", behavior } };
        }

        private static async Task HarnessAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Policy(p => p.Harnesses = new List<RunnerHarnessRule> { Fake("write-file") });
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Local("r1", new RunnerSubject { Access = RunnerAccessEnum.Harness, Harness = "fake", Model = "m" }, "agency")).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                EvaluationReport report = Report(f, "r1");
                CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed && report.Cases.Count > 0, "outcome " + end.Outcome + " " + end.Reason);
                CoreAssert.True(report.Cases.SelectMany(c => c.Trials).Any(t => t.Error == null), "episodes ran");
            }
        }

        private static async Task CancelStopsProcessesAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Policy(p => p.Harnesses = new List<RunnerHarnessRule> { Fake("sleep") });
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Local("r1", new RunnerSubject { Access = RunnerAccessEnum.Harness, Harness = "fake", Model = "m" }, "agency")).ConfigureAwait(false);
                string list = Path.Combine(f.Folder, "processes.json");
                List<int> ids = new List<int>();
                await RunnerFixture.UntilAsync(() =>
                {
                    ids = File.Exists(list) ? System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(list), "\"id\": (\\d+)").Select(m => Int32.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList() : ids;
                    return ids.Count > 0;
                }, "a process is recorded").ConfigureAwait(false);
                await f.SendAsync(new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Cancelled True", end.Outcome + " " + end.HasReport, "end");
                CoreAssert.True(!Report(f, "r1").Complete, "the report says that it is partial");
                await RunnerFixture.UntilAsync(() => ids.All(Ended), "the processes end").ConfigureAwait(false);
            }
        }

        private static bool Ended(int id)
        {
            try
            {
                using (Process p = Process.GetProcessById(id)) return p.HasExited;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }

        private static async Task PauseHoldsRequestsAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r =>
            {
                StubReply reply = Answer(r);
                reply.DelayMs = 20;
                return reply;
            }))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Settings.Concurrency = 2;
                offer.Settings.Trials = 4;
                await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => model.Requests.Count > 4, "requests").ConfigureAwait(false);
                await f.SendAsync(new RunnerRunPause { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>(s => s.State == RunnerRunStateEnum.Paused).ConfigureAwait(false);
                int before = model.Requests.Count;
                await Task.Delay(400, ct).ConfigureAwait(false);
                CoreAssert.Equal(before, model.Requests.Count, "requests while paused");
                CoreAssert.True(f.Server.End("r1") == null, "not ended");
                await f.SendAsync(new RunnerRunResume { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                EvaluationReport report = Report(f, "r1");
                CoreAssert.True(report.Complete && report.Cases.All(c => c.Trials.Count == 4), "every trial ran");
                CoreAssert.True(model.Requests.Count > before, "requests after the pause");
            }
        }

        private static async Task ContentAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => StubReply.Text("PRIVATE-REPLY-TEXT")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Policy(p => p.MaxRuns = 2);
                await f.StartAsync().ConfigureAwait(false);
                foreach (string id in new string[] { "with", "without" })
                {
                    RunnerRunOffer offer = Offer(id, model);
                    offer.CaptureContent = id == "with";
                    offer.Settings.Transcripts = TranscriptRetentionEnum.All;
                    await f.SendAsync(offer).ConfigureAwait(false);
                    await f.EndAsync(id).ConfigureAwait(false);
                }
                CoreAssert.True(f.Server.Records("with").Exists(r => r.Data!.Value.GetRawText().Contains("PRIVATE-REPLY", StringComparison.Ordinal)), "with capture the reply is there");
                List<RunnerRecord> without = f.Server.Records("without");
                CoreAssert.True(without.Count > 5 && !without.Exists(r => r.Data!.Value.GetRawText().Contains("PRIVATE-REPLY", StringComparison.Ordinal)), "without capture it is not");
                CoreAssert.Equal(Scores(Report(f, "with")), Scores(Report(f, "without")), "scores do not depend on it");
            }
        }

        private static async Task SuitesAsync(CancellationToken ct)
        {
            string root = RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found.");
            string file = Directory.EnumerateFiles(Path.Combine(root, "suites", "output"), "*.json", SearchOption.AllDirectories).OrderBy(p => p, StringComparer.Ordinal).First();
            using (StubModelServer model = new StubModelServer(Answer))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Settings.IncludeBuiltInSuites = false;
                offer.Settings.Dimensions = new List<string> { "output" };
                offer.Settings.Suites = new List<RunnerSuiteFile> { new RunnerSuiteFile { Name = "mine.json", Content = File.ReadAllText(file) } };
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed && Report(f, "r1").Cases.Count > 0, end.Outcome + " " + end.Reason);
                offer.RunId = "r2";
                offer.Settings.Suites = new List<RunnerSuiteFile> { new RunnerSuiteFile { Name = "bad.json", Content = "{ not json" } };
                await f.SendAsync(offer).ConfigureAwait(false);
                end = await f.EndAsync("r2").ConfigureAwait(false);
                CoreAssert.Equal("Failed invalidConfiguration", end.Outcome + " " + end.Code, "a bad suite: " + end.Reason);
            }
        }

        private static async Task BadSettingsAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(Answer))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model);
                offer.Settings.Dimensions = new List<string> { "no-such-dimension" };
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Failed invalidConfiguration", end.Outcome + " " + end.Code, "end");
                CoreAssert.True((end.Reason ?? "").Contains("no-such-dimension", StringComparison.Ordinal), "reason: " + end.Reason);
            }
        }

        private static async Task SubjectProbeAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => r.Tools.Count < 1 ? StubReply.Text("  I am a stub.  ")
                : r.Model == "refuses" ? new StubReply { StatusCode = 400, RawBody = "{\"error\":{\"message\":\"no tools\"}}" }
                : r.Model == "breaks" ? new StubReply { StatusCode = 401 }
                : r.Model == "ignores" ? StubReply.Text("It is noon.")
                : new StubReply { ToolCalls = new List<ToolCall> { new ToolCall { Id = "1", Name = "get_time", ArgumentsJson = "{}" } } }))
            {
                foreach (KeyValuePair<string, string?> item in new Dictionary<string, string?> { { "calls", ToolCallings.Works }, { "ignores", ToolCallings.NotCalled }, { "refuses", ToolCallings.Refused }, { "breaks", null } })
                {
                    SubjectProbeResult found = await ProbeAsync(model, item.Key, true, ct).ConfigureAwait(false);
                    CoreAssert.Equal(item.Value, found.ToolCalling, item.Key);
                    CoreAssert.True(found.Problem == null && found.Reply == "I am a stub." && found.DurationMs > 0, item.Key + ": " + found.Problem + " " + found.Reply);
                }
                int before = model.Requests.Count;
                CoreAssert.Equal(ToolCallings.Off, (await ProbeAsync(model, "calls", false, ct).ConfigureAwait(false)).ToolCalling, "tools are off");
                CoreAssert.Equal(before + 1, model.Requests.Count, "nothing is asked about tools that are off");
            }
            SubjectProbeResult odd = new SubjectProbeResult { DurationMs = Double.NaN, FirstOutputMs = -1, OutputTokensPerSecond = Double.PositiveInfinity, InputTokens = -5 };
            CoreAssert.True(odd.DurationMs == 0 && odd.FirstOutputMs == 0 && odd.OutputTokensPerSecond == null && odd.InputTokens == 0, "values out of range");
        }

        private static async Task<SubjectProbeResult> ProbeAsync(StubModelServer server, string model, bool tools, CancellationToken ct)
        {
            SubjectSpec spec = new SubjectSpec { Access = "api", Provider = "openai", Endpoint = server.OpenAiEndpoint.ToString(), Model = model, EnableTools = tools };
            using (ISubject subject = SubjectFactory.Create(spec, name => null, null).Subject!) return await SubjectProbe.RunAsync(subject, tools, ct).ConfigureAwait(false);
        }

        private static async Task SubjectRequestsAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => r.Model == "broken" ? new StubReply { StatusCode = 404 } : r.Model == "silent" ? StubReply.Text(" ") : StubReply.Text("ready")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                RunnerSubject subject = Offer("x", model).Subject;
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "ok", Subject = subject }).ConfigureAwait(false);
                RunnerSubjectTestResult ok = await f.ReceivedAsync<RunnerSubjectTestResult>(r => r.CorrelationId == "ok").ConfigureAwait(false);
                CoreAssert.Equal("True ready stub-model-a", ok.Success + " " + ok.Reply + " " + ok.ServedModel, "test");
                await f.SendAsync(new RunnerModelListRequest { CorrelationId = "list", Subject = subject }).ConfigureAwait(false);
                CoreAssert.Equal("stub-model-a,stub-model-b", String.Join(",", (await f.ReceivedAsync<RunnerModelListResult>().ConfigureAwait(false)).Models), "models");
                subject.Model = "broken";
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "bad", Subject = subject }).ConfigureAwait(false);
                RunnerSubjectTestResult bad = await f.ReceivedAsync<RunnerSubjectTestResult>(r => r.CorrelationId == "bad").ConfigureAwait(false);
                subject.Model = "silent";
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "silent", Subject = subject }).ConfigureAwait(false);
                RunnerSubjectTestResult silent = await f.ReceivedAsync<RunnerSubjectTestResult>(r => r.CorrelationId == "silent").ConfigureAwait(false);
                CoreAssert.True(!silent.Success && silent.Code == RunnerErrorCodes.EmptyReply && silent.Reason == EmptyReply.Text, silent.Code + " " + silent.Reason);
                CoreAssert.True(!bad.Success && bad.Code == RunnerErrorCodes.SubjectFailed && (bad.Reason ?? "").Contains("404", StringComparison.Ordinal), bad.Code + " " + bad.Reason);
            }
        }

        private static async Task LeftoversAtStartAsync(CancellationToken ct)
        {
            ProcessStartInfo info = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true };
            foreach (string a in new string[] { FakeHarnessPaths.Dll(), "--behavior", "sleep" }) info.ArgumentList.Add(a);
            using (RunnerFixture f = new RunnerFixture())
            using (Process left = Process.Start(info)!)
            {
                try
                {
                    left.StandardInput.Close();
                    new RunnerProcessLedger(f.Folder, new MemoryRunnerLog()).Started(left);
                    await f.StartAsync().ConfigureAwait(false);
                    CoreAssert.True(left.WaitForExit(10000), "the process still runs");
                    CoreAssert.True(f.Log.Lines.Exists(l => l.Contains("Stopped process " + left.Id, StringComparison.Ordinal)), "the log says so");
                }
                finally
                {
                    if (!left.HasExited) left.Kill(true);
                }
            }
        }

        private static async Task LeftoversAsync(CancellationToken ct)
        {
            string folder = RunnerFixture.TempFolder();
            List<Process> processes = new List<Process>();
            try
            {
                RunnerProcessLedger before = new RunnerProcessLedger(folder, new MemoryRunnerLog());
                for (int i = 0; i < 3; i++)
                {
                    ProcessStartInfo info = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, RedirectStandardOutput = true };
                    foreach (string a in new string[] { FakeHarnessPaths.Dll(), "--behavior", "sleep" }) info.ArgumentList.Add(a);
                    Process p = Process.Start(info)!;
                    p.StandardInput.Close();
                    processes.Add(p);
                    before.Started(p);
                }
                before.Ended(processes[2].Id);
                // The second id was used again by another program since: its start time differs.
                string file = Path.Combine(folder, "processes.json");
                // Linux counts start times in steps of 10 ms, so two entries can have equal times: change one entry, not a text.
                System.Text.Json.Nodes.JsonArray entries = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(file))!.AsArray();
                entries.Single(e => (int)e!["id"]! == processes[1].Id)!["startedUtc"] = "2001-01-01T00:00:00Z";
                File.WriteAllText(file, entries.ToJsonString());
                CoreAssert.Equal(1, new RunnerProcessLedger(folder, new MemoryRunnerLog()).StopLeftovers(), "stopped");
                CoreAssert.True(processes[0].WaitForExit(10000), "the leftover is stopped");
                await Task.Delay(200, ct).ConfigureAwait(false);
                CoreAssert.True(!processes[1].HasExited && !processes[2].HasExited, "others are left alone");
                CoreAssert.True(!File.Exists(file), "the list is cleared");
                File.WriteAllText(file, "damaged");
                CoreAssert.Equal(0, new RunnerProcessLedger(folder, new MemoryRunnerLog()).StopLeftovers(), "a damaged list stops nothing");
            }
            finally
            {
                foreach (Process p in processes)
                {
                    if (!p.HasExited) p.Kill(true);
                    p.Dispose();
                }
                Directory.Delete(folder, true);
            }
        }
    }
}

namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Hosting;
    using Waffle.Performance;
    using Waffle.Reporting;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Performance measurements on the runner, with the real executor.
    /// </summary>
    public static class RunnerPerformanceTests
    {
        private const string _Suite = "RunnerPerformance";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Performance measurements on the runner", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Measured", "The step of a profile is measured, and scores and hash stay those of a run without it", MeasuredAsync),
                new TestCaseDescriptor(_Suite, "Progress", "Heartbeats carry the measurements that are done and planned", ProgressAsync),
                new TestCaseDescriptor(_Suite, "Only", "The step can be the only one of a run", OnlyAsync),
                new TestCaseDescriptor(_Suite, "Limits", "Measurements stay within the places and requests the runner's owner allows", LimitsAsync),
                new TestCaseDescriptor(_Suite, "Pause", "A paused run begins no measurement, and then measures the rest once", PauseAsync),
                new TestCaseDescriptor(_Suite, "Budget", "A limit of the run counts for cases and measurements together", BudgetAsync),
                new TestCaseDescriptor(_Suite, "Content", "Without content capture nothing the endpoint said leaves the runner", ContentAsync),
                new TestCaseDescriptor(_Suite, "Resume", "A run that crashed while it measured sends no case again and measures from the start", ResumeAsync),
                new TestCaseDescriptor(_Suite, "Shared", "A measurement names another run of the runner only when the server says that both belong together", SharedAsync),
                new TestCaseDescriptor(_Suite, "Limiter", "The limiter gives back every place, also when it is refused or cancelled", LimiterAsync)
            });
        }

        private static bool Probe(StubRequest r)
        {
            return r.LastUserText.Contains("The list above is filler.", StringComparison.Ordinal);
        }

        private static JsonElement Profile(int repetitions, bool behavior = true, string levels = "")
        {
            string text = "{\"schemaVersion\":\"1.0\",\"name\":\"m\",\"steps\":{\"behavior\":{\"enabled\":" + (behavior ? "true" : "false") + "},\"performance\":{\"warmupIterations\":0,\"repetitions\":" + repetitions + ",\"inputTokens\":[200],\"outputTokens\":16" + (levels.Length > 0 ? ",\"concurrencyLevels\":[" + levels + "]" : "")
                + ",\"probes\":{\"throughput\":{\"enabled\":false},\"input-scaling\":{\"enabled\":false},\"context-window\":{\"enabled\":false}" + (levels.Length > 0 ? "" : ",\"concurrency\":{\"enabled\":false}") + "}}}}";
            using (JsonDocument doc = JsonDocument.Parse(text)) return doc.RootElement.Clone();
        }

        private static RunnerRunOffer Offer(string runId, StubModelServer model, JsonElement? profile)
        {
            RunnerRunOffer o = RunnerFixture.Offer(runId);
            o.Subject.Endpoint = model.OpenAiEndpoint.AbsoluteUri;
            o.Subject.Model = "stub-model-a";
            o.Settings = new RunnerRunSettings { Dimensions = new List<string> { "output" }, Variants = 1, Trials = 1, Seed = 11, MaxRetries = 0 };
            if (profile != null) o.Profile = profile;
            return o;
        }

        private static EvaluationReport Report(RunnerFixture f, string runId)
        {
            return JsonReportWriter.Deserialize(f.Server.Records(runId).Last(r => r.Kind == "report").Data!.Value.GetRawText());
        }

        private static string Scores(EvaluationReport report)
        {
            return report.ConfigurationHash + " " + report.Overall.Score + "\n" + String.Join("\n", report.Cases.OrderBy(c => c.CaseId, StringComparer.Ordinal).Select(c => c.CaseId + " " + c.Score));
        }

        private static async Task MeasuredAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => StubReply.Text("4")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                CoreAssert.True(new EvaluatorRunnerExecutor().Capabilities.Contains(RunnerCapabilities.Performance), "the runner says that it can");
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("plain", model, null)).ConfigureAwait(false);
                await f.EndAsync("plain").ConfigureAwait(false);
                CoreAssert.True(!model.Requests.Any(Probe) && Report(f, "plain").Performance == null, "nothing is measured unless it is asked for");
                await f.SendAsync(Offer("r1", model, Profile(5))).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                EvaluationReport report = Report(f, "r1");
                CoreAssert.Equal("Completed 5", end.Outcome + " " + model.Requests.Count(Probe), "end: " + end.Reason);
                CoreAssert.True(report.Performance!.Complete && report.Performance.Samples.Count == 5 && report.Performance.Workloads.Single(w => w.Total.Count == 5) != null, "measurements");
                CoreAssert.True(!f.Server.Records("r1").Last(r => r.Kind == "report").Data!.Value.GetRawText().Contains("The list above is filler.", StringComparison.Ordinal), "the report has no prompts of probes");
                CoreAssert.Equal(Scores(Report(f, "plain")), Scores(report), "hash and scores");
                f.NoViolations();
            }
        }

        private static async Task SharedAsync(CancellationToken ct)
        {
            foreach (string?[] groups in new string?[][] { new string?[] { "t1", "t1" }, new string?[] { "t1", "t2" }, new string?[] { null, null }, new string?[] { "t1", null } })
            {
                // The other run gets no answer until the measurement waits for its place, so it is beside it however slowly that starts.
                int held = 0;
                using (ManualResetEventSlim open = new ManualResetEventSlim(false))
                using (StubModelServer model = new StubModelServer(r =>
                {
                    if (Probe(r)) return StubReply.Text("4");
                    Interlocked.Increment(ref held);
                    open.Wait(TimeSpan.FromSeconds(60), ct);
                    return StubReply.Text("4");
                }))
                using (RunnerFixture f = new RunnerFixture { Executor = null })
                {
                    f.Policy(p => p.MaxRuns = 2);
                    await f.StartAsync().ConfigureAwait(false);
                    RunnerRunOffer other = Offer("run_other", model, null);
                    other.Settings.Variants = 3;
                    other.Settings.Concurrency = 2;
                    other.Group = groups[1];
                    await f.SendAsync(other).ConfigureAwait(false);
                    // All it may send at a time, so nothing of it can be what waits below.
                    await RunnerFixture.UntilAsync(() => Volatile.Read(ref held) == 2, "the other run sends").ConfigureAwait(false);
                    RunnerRunOffer mine = Offer("run_mine", model, Profile(3, false));
                    mine.Group = groups[0];
                    await f.SendAsync(mine).ConfigureAwait(false);
                    await RunnerFixture.UntilAsync(() => f.Agent!.WaitingRequests > 0, "the measurement waits for its place").ConfigureAwait(false);
                    // Waits of less than 10 ms in all are not told. This one is longer, because it has begun already.
                    await Task.Delay(200, ct).ConfigureAwait(false);
                    open.Set();
                    await f.EndAsync("run_mine").ConfigureAwait(false);
                    await f.EndAsync("run_other").ConfigureAwait(false);
                    bool same = groups[0] != null && groups[0] == groups[1];
                    ReportMessage warning = Report(f, "run_mine").Performance!.Messages!.Single(m => m.Code == ReportMessageCodes.MeasurementShared);
                    CoreAssert.Equal(same ? "run_other" : null, warning.Parameters.GetValueOrDefault("runs"), groups[0] + " beside " + groups[1]);
                    CoreAssert.Equal(same, f.Server.Records("run_mine").Any(r => r.Data?.GetRawText().Contains("run_other", StringComparison.Ordinal) == true), "everything that was sent, " + groups[0] + " beside " + groups[1]);
                    f.NoViolations();
                }
            }
        }

        private static async Task ProgressAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => new StubReply { Content = "4", DelayMs = 40 }))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", model, Profile(20))).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                List<RunnerActiveRun> seen = f.Server.Messages.OfType<RunnerHeartbeat>().SelectMany(h => h.ActiveRuns).Where(r => r.RunId == "r1" && r.TotalMeasurements > 0).ToList();
                CoreAssert.True(seen.Count > 2 && seen.All(r => r.TotalMeasurements == 20 && r.Measurements <= 20 && r.CompletedTrials == r.TotalTrials), "after the cases: " + String.Join(" ", seen.Select(r => r.Measurements + "/" + r.TotalMeasurements)));
                CoreAssert.True(seen.Select(r => r.Measurements).Distinct().Count() > 2 && seen.Zip(seen.Skip(1)).All(p => p.First.Measurements <= p.Second.Measurements), "it goes up");
            }
        }

        private static async Task OnlyAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => StubReply.Text("4")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", model, Profile(4, false))).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                EvaluationReport report = Report(f, "r1");
                CoreAssert.Equal("Completed 4 0 True", end.Outcome + " " + model.Requests.Count + " " + report.Cases.Count + " " + (report.Overall.Score == null), "only the measurement: " + end.Reason);
            }
        }

        private static async Task LimitsAsync(CancellationToken ct)
        {
            int running = 0;
            int most = 0;
            object held = new object();
            using (StubModelServer model = new StubModelServer(r =>
            {
                lock (held) most = Math.Max(most, ++running);
                Thread.Sleep(15);
                lock (held) running--;
                return StubReply.Text("4");
            }))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Policy(p => p.MaxConcurrency = 2);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", model, Profile(4, false, "1, 2, 64"))).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed && most == 2, "at most two requests: " + most + " " + end.Reason);
                CoreAssert.True(Report(f, "r1").Performance!.Workloads.All(w => w.Concurrency <= 2), "nobody reads that 64 were measured");
            }
        }

        private static async Task PauseAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => new StubReply { Content = "4", DelayMs = 40 }))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", model, Profile(20, false))).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => model.Requests.Count > 3, "measurements").ConfigureAwait(false);
                await f.SendAsync(new RunnerRunPause { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>(s => s.State == RunnerRunStateEnum.Paused).ConfigureAwait(false);
                int before = model.Requests.Count;
                await Task.Delay(400, ct).ConfigureAwait(false);
                CoreAssert.True(before == model.Requests.Count && before < 20 && f.Server.End("r1") == null, "requests while paused: " + before + " " + model.Requests.Count);
                await f.SendAsync(new RunnerRunResume { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed 20 20", end.Outcome + " " + model.Requests.Count + " " + Report(f, "r1").Performance!.Samples.Count, "end: " + end.Reason);
            }
        }

        private static async Task BudgetAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => StubReply.Text("4")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("plain", model, null)).ConfigureAwait(false);
                await f.EndAsync("plain").ConfigureAwait(false);
                RunnerRunOffer offer = Offer("r1", model, Profile(5));
                // Questions about the context window are no requests of the run.
                offer.Settings.MaxRequests = model.Requests.Count(q => q.Provider == "openai") + 2;
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                EvaluationReport report = Report(f, "r1");
                CoreAssert.Equal("Incomplete 2 True", end.Outcome + " " + model.Requests.Count(Probe) + " " + report.Complete, "what was left: " + end.Reason);
                CoreAssert.True(end.Reason == PerformanceOutcome.Problem(report)!.Text && Scores(report) == Scores(Report(f, "plain")), "reason and scores: " + end.Reason);
            }
        }

        private static async Task ContentAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => Probe(r) ? new StubReply { StatusCode = 400, RawBody = "{\"error\":{\"message\":\"PRIVATE-REPLY-TEXT\"}}" } : StubReply.Text("4")))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                foreach (bool content in new bool[] { true, false })
                {
                    RunnerRunOffer offer = Offer("c" + content, model, Profile(5));
                    offer.CaptureContent = content;
                    await f.SendAsync(offer).ConfigureAwait(false);
                    RunnerRunCompleted end = await f.EndAsync(offer.RunId).ConfigureAwait(false);
                    CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Incomplete && end.Reason!.Contains("failed iterations", StringComparison.Ordinal), "a failing endpoint ends the step: " + end.Reason);
                    CoreAssert.Equal(content, end.Reason!.Contains("PRIVATE", StringComparison.Ordinal) || f.Server.Records(offer.RunId).Exists(r => r.Data!.Value.GetRawText().Contains("PRIVATE-REPLY", StringComparison.Ordinal)), "text of the endpoint with content " + content);
                    CoreAssert.True(Report(f, offer.RunId).Overall.Score != null, "the scores stay");
                }
            }
        }

        private static async Task ResumeAsync(CancellationToken ct)
        {
            using (StubModelServer model = new StubModelServer(r => new StubReply { Content = "4", DelayMs = Probe(r) ? 60 : 0 }))
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", model, Profile(12))).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => model.Requests.Count(Probe) > 3, "measurements").ConfigureAwait(false);
                int cases = model.Requests.Count(r => !Probe(r));
                await f.CrashAsync().ConfigureAwait(false);
                CoreAssert.True(f.Server.End("r1") == null, "interrupted");
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Completed 2 " + cases + " 12", end.Outcome + " " + end.Attempt + " " + model.Requests.Count(r => !Probe(r)) + " " + Report(f, "r1").Performance!.Samples.Count, "end: " + end.Reason);
                f.NoViolations();
            }
        }

        private static async Task LimiterAsync(CancellationToken ct)
        {
            RunnerPauseGate gate = new RunnerPauseGate();
            HostConcurrencyLimiter places = new HostConcurrencyLimiter(1, 1);
            RunnerPerformanceLimiter limiter = new RunnerPerformanceLimiter(gate, places);
            ConcurrencyRequest request = new ConcurrencyRequest { Host = "h" };
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerPerformanceLimiter(null!, places), "gate");
            CoreAssert.Throws<ArgumentNullException>(() => new RunnerPerformanceLimiter(gate, null!), "limiter");
            IDisposable first = await limiter.AcquireAsync(request, ct).ConfigureAwait(false);
            CoreAssert.Equal("1 1", gate.Active + " " + places.Active, "one is held");
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                Task<IDisposable> second = limiter.AcquireAsync(request, stop.Token);
                await RunnerFixture.UntilAsync(() => gate.Active == 2, "the second waits").ConfigureAwait(false);
                await stop.CancelAsync().ConfigureAwait(false);
                bool cancelled = false;
                try
                {
                    (await second.ConfigureAwait(false)).Dispose();
                }
                catch (OperationCanceledException)
                {
                    cancelled = true;
                }
                CoreAssert.True(cancelled, "the second is cancelled");
            }
            CoreAssert.Equal("1 1", gate.Active + " " + places.Active, "a cancelled one holds nothing");
            int idle = 0;
            gate.Pause(() => idle++);
            Task<IDisposable> later = limiter.AcquireAsync(request, ct);
            CoreAssert.True(idle == 0 && !later.IsCompleted, "the pause waits for the first");
            first.Dispose();
            first.Dispose();
            CoreAssert.Equal("1 0 0 False", idle + " " + gate.Active + " " + places.Active + " " + later.IsCompleted, "idle once, and nothing begins");
            gate.Resume();
            (await later.ConfigureAwait(false)).Dispose();
            CoreAssert.Equal("0 0", gate.Active + " " + places.Active, "all given back");
        }
    }
}

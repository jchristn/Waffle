namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Stub;
    using Touchstone.Core;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A run that ended before it was complete continues under a later lease, and what it used before stays counted.
    /// </summary>
    public static class RunnerContinueTests
    {
        private const string _Suite = "RunnerContinue";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Continuing a run under a later lease", new List<TestCaseDescriptor>
            {
                Case("Cases", "Cancelled twice with a restart in between, a run does each trial once and counts every request", CasesAsync),
                new TestCaseDescriptor(_Suite, "Packs", "Task packs continue in the same way, and a cancelled part delivers what it has", PacksAsync, null, PackBuilder.NeedsShell),
                Case("JudgeLimits", "The limits of an offer count the judge, also over several leases, unless they are told not to", JudgeLimitsAsync),
                Case("Lost", "Without the journals the run starts over, and the server knows it before", LostAsync),
                Case("Discard", "Journals of a run that the server does not want any more are deleted", DiscardAsync),
                Case("Replaced", "A lease that was replaced while it ran leaves its trials to the next one", ReplacedAsync),
                Case("Kept", "Kept runs are bounded, survive damage and belong to one enrollment", KeptAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static StubModelServer Model()
        {
            return new StubModelServer(r =>
            {
                StubReply ret = StubReply.Text(r.Model == "stub-model-b" ? "VERDICT: PASS\nEVIDENCE: fine" : "yes");
                ret.DelayMs = 25;
                return ret;
            });
        }

        private static RunnerRunOffer Offer(string runId, long epoch, StubModelServer model)
        {
            RunnerRunOffer o = RunnerFixture.Offer(runId, epoch);
            o.Subject.Endpoint = model.OpenAiEndpoint.AbsoluteUri;
            o.Subject.Model = "stub-model-a";
            o.Settings = new RunnerRunSettings { Dimensions = new List<string> { "output", "writing.clarity" }, Variants = 1, Trials = 2, Concurrency = 1, MaxRetries = 0 };
            o.Judge = new RunnerJudge { Subject = RunnerFixture.Offer("j").Subject, InputPerMillionTokens = 1000, OutputPerMillionTokens = 1000 };
            o.Judge.Subject.Endpoint = model.OpenAiEndpoint.AbsoluteUri;
            o.Judge.Subject.Model = "stub-model-b";
            return o;
        }

        private static List<string> Trials(RunnerFixture f, string runId, long epoch)
        {
            return f.Server.Records(runId, epoch).Where(r => r.Kind == "trial").Select(r => r.Data!.Value.GetProperty("caseId").GetString() + "#" + r.Data!.Value.GetProperty("trial").GetInt32()).ToList();
        }

        private static EvaluationReport Report(RunnerFixture f, string runId, long epoch)
        {
            return JsonReportWriter.Deserialize(f.Server.Records(runId, epoch).Last(r => r.Kind == "report").Data!.Value.GetRawText());
        }

        private static PackEvaluation Packs(RunnerFixture f, string runId, long epoch)
        {
            return JsonSerializer.Deserialize(f.Server.Records(runId, epoch).Last(r => r.Kind == "packs").Data!.Value.GetRawText(), PackJsonContext.Default.PackEvaluation)!;
        }

        private static bool Continues(RunnerFixture f, string runId, long epoch)
        {
            return f.Server.Stored(runId, epoch).OfType<RunnerRunStateMessage>().Last(s => s.State == RunnerRunStateEnum.Running).Continues;
        }

        private static async Task<RunnerRunCompleted> CancelAsync(RunnerFixture f, string runId, long epoch, Func<bool> when)
        {
            await RunnerFixture.UntilAsync(when, "enough to cancel").ConfigureAwait(false);
            await f.SendAsync(new RunnerRunCancel { RunId = runId, LeaseEpoch = epoch }).ConfigureAwait(false);
            RunnerRunCompleted end = await f.EndAsync(runId, epoch).ConfigureAwait(false);
            CoreAssert.Equal("Cancelled", end.Outcome.ToString(), "end of lease " + epoch);
            return end;
        }

        private static async Task CasesAsync(CancellationToken ct)
        {
            using (StubModelServer model = Model())
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", 1, model)).ConfigureAwait(false);
                RunnerRunCompleted end = await CancelAsync(f, "r1", 1, () => Trials(f, "r1", 1).Count > 4).ConfigureAwait(false);
                CoreAssert.True(end.CanContinue && end.HasReport, "the server is told that the trials stay");
                int first = Trials(f, "r1", 1).Count;
                await f.SendAsync(Offer("r1", 2, model)).ConfigureAwait(false);
                await CancelAsync(f, "r1", 2, () => Trials(f, "r1", 2).Count > 2).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerHeartbeat>().Last().KeptRuns.Any(k => k.RunId == "r1" && k.LeaseEpoch == 2), "the heartbeat names the kept run").ConfigureAwait(false);
                await f.StopAsync().ConfigureAwait(false);
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.Equal("r1 2", String.Join(",", f.Server.Messages.OfType<RunnerHandshake>().Last().KeptRuns.Select(k => k.RunId + " " + k.LeaseEpoch)), "kept over a restart");
                await f.SendAsync(Offer("r1", 3, model)).ConfigureAwait(false);
                end = await f.EndAsync("r1", 3).ConfigureAwait(false);
                CoreAssert.Equal("Completed 3 False", end.Outcome + " " + end.Attempt + " " + end.CanContinue, "end: " + end.Reason);
                CoreAssert.True(!Continues(f, "r1", 1) && Continues(f, "r1", 2) && Continues(f, "r1", 3), "the later leases continue");

                EvaluationReport report = Report(f, "r1", 3);
                int trials = report.Cases.Sum(c => c.Trials.Count(t => t.Status == TrialStatusEnum.Graded));
                CoreAssert.True(report.Complete && trials > first, "complete with " + trials);
                int asked = model.Requests.Count(r => r.Model == "stub-model-a");
                int judged = model.Requests.Count(r => r.Model == "stub-model-b");
                // Only a request that was under way when the run was cancelled is sent again.
                CoreAssert.True(asked >= trials && asked <= trials + 2, "requests at the model: " + asked + " for " + trials + " trials");
                CoreAssert.True(report.Usage.Requests >= trials && report.Usage.Requests <= asked, "requests in the report: " + report.Usage.Requests + " of " + asked);
                CoreAssert.True(report.Usage.JudgeRequests >= judged - 2 && report.Usage.JudgeRequests <= judged && report.Usage.JudgeInputTokens > 0 && report.Usage.JudgeCostUsd > 0, "judge: " + report.Usage.JudgeRequests + " of " + judged + ", " + report.Usage.JudgeCostUsd);
                List<string> records = Trials(f, "r1", 3);
                CoreAssert.Equal(records.Count, records.Distinct().Count(), "each record once in a lease");
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerHeartbeat>().Last().KeptRuns.Count == 0, "a complete run is not kept").ConfigureAwait(false);
                CoreAssert.Equal(0, Directory.GetDirectories(Path.Combine(f.Folder, "kept")).Length, "folders");
                f.NoViolations();
            }
        }

        private static async Task JudgeLimitsAsync(CancellationToken ct)
        {
            using (StubModelServer model = Model())
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);

                async Task<EvaluationReport> RunAsync(string id, long epoch, long? limit, bool? include)
                {
                    RunnerRunOffer o = Offer(id, epoch, model);
                    o.Settings.Dimensions = new List<string> { "writing.clarity" };
                    o.Settings.MaxRequests = limit;
                    o.Settings.LimitsIncludeJudge = include;
                    await f.SendAsync(o).ConfigureAwait(false);
                    await f.EndAsync(id, epoch).ConfigureAwait(false);
                    return Report(f, id, epoch);
                }

                UsageSummary whole = (await RunAsync("whole", 1, null, null).ConfigureAwait(false)).Usage;
                CoreAssert.True(whole.JudgeRequests > 1, "judged");
                foreach (bool? include in new bool?[] { null, true })
                {
                    EvaluationReport cut = await RunAsync("cut" + include, 1, whole.RequestsWithJudge - 1, include).ConfigureAwait(false);
                    CoreAssert.True(!cut.Complete && cut.Usage.RequestsWithJudge < whole.RequestsWithJudge && cut.IncompleteReason!.Contains("the judge included", StringComparison.Ordinal), "one too few: " + cut.IncompleteReason);
                }
                EvaluationReport alone = await RunAsync("alone", 1, whole.Requests, false).ConfigureAwait(false);
                CoreAssert.True(alone.Complete && alone.Usage.JudgeRequests == whole.JudgeRequests, "only the model counts: " + alone.IncompleteReason);

                // A later lease of the same run goes on with a higher limit, and counts what the judge used in the first one.
                EvaluationReport part = await RunAsync("again", 1, 3, null).ConfigureAwait(false);
                CoreAssert.True(!part.Complete && part.Usage.RequestsWithJudge <= 3 && part.Usage.JudgeRequests > 0, "first lease: " + part.Usage.RequestsWithJudge);
                EvaluationReport more = await RunAsync("again", 2, 4, null).ConfigureAwait(false);
                CoreAssert.True(!more.Complete && more.Usage.RequestsWithJudge <= 4 && more.Usage.RequestsWithJudge > part.Usage.RequestsWithJudge, "second lease: " + more.Usage.RequestsWithJudge + " after " + part.Usage.RequestsWithJudge);
                EvaluationReport end = await RunAsync("again", 3, null, null).ConfigureAwait(false);
                CoreAssert.True(end.Complete && end.Overall.Score == (await RunAsync("same", 1, null, null).ConfigureAwait(false)).Overall.Score, "the end: " + end.IncompleteReason);
                f.NoViolations();
            }
        }

        private static async Task PacksAsync(CancellationToken ct)
        {
            using (StubModelServer model = Model())
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                string runs = Path.Combine(RunnerFixture.TempFolder(), "runs");
                PackBuilder builder = new PackBuilder();
                foreach (string id in new List<string> { "a", "b", "c", "d", "e", "f", "g" }) builder.Task(id, "{'type':'command','commands':[" + PackBuilder.Sh("grep -q done value.txt") + "]}");
                string folder = Path.Combine(RunnerFixture.TempFolder(), "pack");
                string hash = builder.Save(folder);
                f.Policy(p =>
                {
                    p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "pack", Path = folder, Sha256 = hash } };
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "worker", Executable = "sh", Arguments = new List<string> { "-c", "read x; sleep 0.15; echo x >> " + runs + "; echo done > value.txt" } } };
                });
                await f.StartAsync().ConfigureAwait(false);
                // Packs alone, then with cases before them.
                foreach (bool cases in new List<bool> { false, true })
                {
                    if (File.Exists(runs)) File.Delete(runs);
                    string id = cases ? "both" : "packs";
                    RunnerRunOffer offer = Offer(id, 1, model);
                    offer.Judge = null;
                    offer.Subject = new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "worker" };
                    offer.Packs = new List<RunnerPackRef> { new RunnerPackRef { Name = "pack", Sha256 = hash } };
                    offer.Settings = new RunnerRunSettings { Trials = 1, Variants = 1, Concurrency = 1, MaxRetries = 0, Dimensions = new List<string> { "output.json" } };
                    if (!cases) using (JsonDocument doc = JsonDocument.Parse("{\"schemaVersion\":\"1.0\",\"name\":\"only packs\",\"steps\":{\"behavior\":{\"enabled\":false}}}")) offer.Profile = doc.RootElement.Clone();
                    for (int epoch = 1; epoch < 3; epoch++)
                    {
                        int now = epoch;
                        offer.LeaseEpoch = epoch;
                        // A limit that was raised between the parts says nothing about the trials that are there.
                        offer.Settings.MaxRequests = 1000 * epoch;
                        await f.SendAsync(offer).ConfigureAwait(false);
                        await CancelAsync(f, id, epoch, () => f.Server.Records(id, now).Count(r => r.Kind == "packTrial") >= 2 * now).ConfigureAwait(false);
                        PackEvaluation part = Packs(f, id, epoch);
                        CoreAssert.True(!part.Complete && part.Packs.Single().Tasks.Sum(t => t.Trials.Count) >= 2 * epoch && part.InputTokens > 0, id + ": the cancelled part is delivered");
                        if (epoch == 1)
                        {
                            await f.StopAsync().ConfigureAwait(false);
                            await f.StartAsync().ConfigureAwait(false);
                        }
                    }
                    offer.LeaseEpoch = 3;
                    await f.SendAsync(offer).ConfigureAwait(false);
                    RunnerRunCompleted end = await f.EndAsync(id, 3).ConfigureAwait(false);
                    PackEvaluation all = Packs(f, id, 3);
                    CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed && all.Complete && all.Packs.Single().Passed == 7, id + ": " + end.Outcome + " " + end.Reason + " " + all.Packs.Single().Passed);
                    CoreAssert.True(Continues(f, id, 2) && Continues(f, id, 3) && !f.Server.Stored(id, 3).OfType<RunnerRunStateMessage>().Any(m => m.Message != null), id + ": nothing started over");
                    int worked = File.ReadAllLines(runs).Length;
                    int planned = 7 + (cases ? Report(f, id, 3).Usage.Requests is long n ? (int)n : 0 : 0);
                    CoreAssert.True(worked >= planned && worked <= planned + 2, id + ": the command ran " + worked + " times for " + planned);
                }
                f.NoViolations();
            }
        }

        private static async Task LostAsync(CancellationToken ct)
        {
            using (StubModelServer model = Model())
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", 1, model)).ConfigureAwait(false);
                await CancelAsync(f, "r1", 1, () => Trials(f, "r1", 1).Count > 2).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => Directory.Exists(Path.Combine(f.Folder, "kept")) && Directory.GetDirectories(Path.Combine(f.Folder, "kept")).Length == 1, "kept").ConfigureAwait(false);
                await f.StopAsync().ConfigureAwait(false);
                Directory.Delete(Path.Combine(f.Folder, "kept"), true);
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.Equal(0, f.Server.Messages.OfType<RunnerHandshake>().Last().KeptRuns.Count, "nothing is kept");
                await f.SendAsync(Offer("r1", 2, model)).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1", 2).ConfigureAwait(false);
                CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed && end.Attempt == 1 && !Continues(f, "r1", 2), "starts over");
            }
        }

        private static async Task DiscardAsync(CancellationToken ct)
        {
            using (StubModelServer model = Model())
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                f.Server.EditAck = (handshake, ack) =>
                {
                    foreach (RunnerKeptRun kept in handshake.KeptRuns) if (kept.RunId == "gone") ack.Runs.Add(new RunnerRunInstruction { RunId = kept.RunId, LeaseEpoch = kept.LeaseEpoch, Action = RunnerInstructionEnum.Discard });
                };
                await f.StartAsync().ConfigureAwait(false);
                foreach (string id in new List<string> { "gone", "stays" })
                {
                    await f.SendAsync(Offer(id, 1, model)).ConfigureAwait(false);
                    await CancelAsync(f, id, 1, () => Trials(f, id, 1).Count > 1).ConfigureAwait(false);
                }
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerHeartbeat>().Last().KeptRuns.Count == 2, "both are kept").ConfigureAwait(false);
                await f.StopAsync().ConfigureAwait(false);
                await f.StartAsync().ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => String.Join(",", f.Server.Messages.OfType<RunnerHeartbeat>().Last().KeptRuns.Select(k => k.RunId)) == "stays", "one is deleted").ConfigureAwait(false);
            }
        }

        private static async Task ReplacedAsync(CancellationToken ct)
        {
            using (StubModelServer model = Model())
            using (RunnerFixture f = new RunnerFixture { Executor = null })
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(Offer("r1", 1, model)).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => Trials(f, "r1", 1).Count > 4, "some trials").ConfigureAwait(false);
                await f.SendAsync(Offer("r1", 2, model)).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1", 2).ConfigureAwait(false);
                EvaluationReport report = Report(f, "r1", 2);
                int trials = report.Cases.Sum(c => c.Trials.Count(t => t.Status == TrialStatusEnum.Graded));
                int asked = model.Requests.Count(r => r.Model == "stub-model-a");
                CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed && Continues(f, "r1", 2) && asked <= trials + 1, asked + " requests for " + trials + " trials");
            }
        }

        private static Task KeptAsync(CancellationToken ct)
        {
            string root = RunnerFixture.TempFolder();
            string work = Path.Combine(root, "work");
            Directory.CreateDirectory(work);
            RunnerKeptRuns kept = new RunnerKeptRuns(root, "rnr_1");
            RunnerKeptFile File_(string id, long epoch, double age = 0)
            {
                return new RunnerKeptFile { RunnerId = "rnr_1", RunId = id, LeaseEpoch = epoch, Attempt = 4, Seed = 9, KeptUtc = DateTime.UtcNow.AddDays(-age) };
            }
            kept.Keep(File_("none", 1), work, 1000);
            File.WriteAllText(Path.Combine(work, "journal-1.jsonl"), "half a line");
            kept.Keep(File_("none", 1), work, 1000);
            CoreAssert.True(!kept.Has("none"), "without a whole line there is nothing to continue");
            File.WriteAllText(Path.Combine(work, "journal-2.jsonl"), new string('x', 99) + "\n");
            File.WriteAllText(Path.Combine(work, "notes.txt"), "no journal");
            kept.Keep(File_("a", 3), work, 1000);
            string target = Path.Combine(root, "target");
            CoreAssert.True(kept.CopyTo("a", 3, target) == null && kept.CopyTo("a", 2, target) == null && kept.CopyTo("b", 9, target) == null && !Directory.Exists(target), "only a later lease of the same run");
            RunnerKeptFile found = kept.CopyTo("a", 4, target)!;
            CoreAssert.Equal("4 9 journal-1.jsonl,journal-2.jsonl", found.Attempt + " " + found.Seed + " " + String.Join(",", Directory.GetFiles(target).Select(n => Path.GetFileName(n)).OrderBy(n => n, StringComparer.Ordinal)), "copied");
            CoreAssert.True(kept.Has("a"), "kept until the run is complete");
            // A run without any work in its later lease leaves the older journals.
            kept.Keep(File_("a", 5), Path.Combine(root, "missing"), 1000);
            CoreAssert.Equal(3L, kept.List().Single().LeaseEpoch, "nothing replaced");

            kept.Keep(File_("old", 1, 31), work, 100000);
            CoreAssert.True(!kept.Has("old") && kept.Has("a"), "too old");
            for (int i = 0; i < RunnerKeptRuns.MaxRuns + 3; i++) kept.Keep(File_("n" + i, 1), work, 1000000);
            CoreAssert.True(kept.List().Count == RunnerKeptRuns.MaxRuns && !kept.Has("a") && !kept.Has("n0") && kept.Has("n" + (RunnerKeptRuns.MaxRuns + 2)), "the oldest go first");
            kept.Keep(File_("z", 1), work, 700);
            CoreAssert.True(kept.Has("z") && kept.List().Count < 4, "too large together: " + kept.List().Count);
            CoreAssert.Equal(kept.List().Count, Directory.GetDirectories(Path.Combine(root, "kept")).Length, "folders");

            Directory.CreateDirectory(Path.Combine(root, "kept", "damaged"));
            File.WriteAllText(Path.Combine(root, "kept", "damaged", "kept.json"), "{");
            Directory.CreateDirectory(Path.Combine(root, "kept", "half.new"));
            CoreAssert.True(new RunnerKeptRuns(root, "rnr_1").List().Count == kept.List().Count && !Directory.Exists(Path.Combine(root, "kept", "damaged")) && !Directory.Exists(Path.Combine(root, "kept", "half.new")), "read again without what is damaged");
            CoreAssert.Equal(0, new RunnerKeptRuns(root, "rnr_2").List().Count, "another enrollment");
            kept.Forget("z");
            kept.Forget("never");
            CoreAssert.True(!kept.Has("z"), "forgotten");
            CoreAssert.Throws<ArgumentException>(() => new RunnerKeptRuns("", "rnr_1"), "folder");
            CoreAssert.Throws<ArgumentNullException>(() => kept.Keep(null!, work, 1), "file");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => kept.Keep(File_("q", 1), work, -1), "bytes");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => kept.CopyTo("q", 0, work), "epoch");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerKeptFile { Attempt = 0 }, "attempt");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunnerKeptRun { LeaseEpoch = 0 }, "lease");
            Directory.Delete(root, true);
            return Task.CompletedTask;
        }
    }
}

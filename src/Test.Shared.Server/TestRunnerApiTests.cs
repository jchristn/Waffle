namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Reporting;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;

    /// <summary>
    /// Runs with changed tests and own cases on runners, and their scores after an import.
    /// </summary>
    public static class TestRunnerApiTests
    {
        private const string _Factory = "ambiguity.clear";

        /// <summary>
        /// The suite for one database.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerTestRunner", "Changed tests on runners", kind) { Options = RunnerLinkApiTests.Options };
            suite.Add("Runs", "A waiting run on a runner keeps changed and own tests that are restored and deleted meanwhile, with the scores of the server", RunsAsync);
            suite.Add("Old", "A runner without the ability gets every other run as before, and never one with changes", OldAsync);
            suite.Add("Parts", "Files go ahead of the offer, complete and with their hashes", PartsAsync);
            suite.Add("Broken", "After a link that broke in the middle, all files are sent again before the offer", BrokenAsync);
            suite.Add("Room", "No file is sent before the runner has room", RoomAsync);
            suite.Add("Refused", "Files that did not arrive are sent again, and too large ones end the run", RefusedAsync);
            suite.Add("Import", "The report of a changed run is imported into the set it belongs to", ImportAsync);
            return suite.Build();
        }

        private static async Task<TestDetail> GetAsync(ServerHost host, CancellationToken ct)
        {
            string suite = (await host.Viewer.GetAsync("/api/v1/suites?builtIn=true", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Suite>>().Objects.Single().Id;
            return (await host.Viewer.GetAsync("/api/v1/suites/" + suite + "/tests/" + _Factory, ct).ConfigureAwait(false)).Expect(200).As<TestDetail>();
        }

        // Writes the first case out, with another name, so that the model still knows the answer.
        private static async Task<TestDetail> ChangeAsync(ServerHost host, string name, CancellationToken ct)
        {
            TestDetail test = await GetAsync(host, ct).ConfigureAwait(false);
            string path = "/api/v1/suites/" + test.SuiteId + "/tests/" + test.Id + "/cases/v0";
            TestCaseDetail one = (await host.Viewer.GetAsync(path, ct).ConfigureAwait(false)).Expect(200).As<TestCaseDetail>();
            one.Definition.Name = name;
            (await host.Admin.PutAsync(path, new { testHash = one.TestHash, definition = one.Definition }, ct).ConfigureAwait(false)).Expect(200);
            return await GetAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task RestoreAsync(ServerHost host, CancellationToken ct)
        {
            TestDetail test = await GetAsync(host, ct).ConfigureAwait(false);
            if (test.Change != null) (await host.Admin.DeleteAsync("/api/v1/suites/" + test.SuiteId + "/tests/" + test.Id + "/changes?testHash=" + test.TestHash, ct).ConfigureAwait(false)).Expect(200);
        }

        private static async Task<ApiReply> PostAsync(ServerHost host, string subject, string runner, CancellationToken ct, string? factoryTests = null, params string[] suiteIds)
        {
            return await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, runnerId = runner, factoryTests, suiteIds, selection = new string[] { "ambiguity.clear" }, settings = ExecutorApiTests.Settings(3, 1) }, ct).ConfigureAwait(false);
        }

        private static async Task<string> FarAsync(ServerHost host, CancellationToken ct)
        {
            return await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "far " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", runnerOnly = true }, ct).ConfigureAwait(false);
        }

        private static RunnerHandshake Hello(RunnerCredential made, bool able)
        {
            RunnerHandshake ret = RawRunner.Handshake(made.RunnerId);
            if (able) ret.Capabilities.Add(RunnerCapabilities.SuiteChanges);
            return ret;
        }

        private static async Task<RunnerSession> LinkAsync(ServerHost host, RunnerCredential made, FakeRunnerConnection link, bool able, CancellationToken ct)
        {
            return (await host.Server.Services.RunnerHub.ConnectAsync(link, Hello(made, able), made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
        }

        private static List<RunnerRunOffer> Offers(FakeRunnerConnection link)
        {
            return link.Sent.OfType<RunnerRunOffer>().ToList();
        }

        private static List<RunnerSuitePart> Parts(FakeRunnerConnection link)
        {
            return link.Sent.OfType<RunnerSuitePart>().ToList();
        }

        private static async Task EndAsync(ServerHost host, string runner, RunnerRunOffer offer, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            await hub.ReceiveAsync(hub.Find(runner)!, new RunnerRunAccepted { CorrelationId = offer.CorrelationId, RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch }, ct).ConfigureAwait(false);
            await hub.ReceiveAsync(hub.Find(runner)!, RunnerLinkApiTests.End(offer, 1, 1, RunnerRunOutcomeEnum.Failed), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, offer.RunId, RunStateEnum.Failed, ct).ConfigureAwait(false);
        }

        // Every file that the offer names is there once, whole, in the parts right before it.
        private static void Complete(IReadOnlyList<RunnerMessage> sent, RunnerRunOffer offer)
        {
            List<RunnerSuiteRef> files = offer.Settings.SuiteRefs ?? new List<RunnerSuiteRef>();
            CoreAssert.True(files.Count > 0 && offer.Settings.Suites.Count < 1, "the offer only names its files");
            List<RunnerSuitePart> parts = sent.TakeWhile(m => m != offer).OfType<RunnerSuitePart>().ToList();
            foreach (RunnerSuiteRef file in files)
            {
                List<RunnerSuitePart> own = parts.Where(p => p.Name == file.Name).TakeLast(parts.Last(p => p.Name == file.Name).Count).ToList();
                CoreAssert.Equal(String.Join(",", Enumerable.Range(0, own[0].Count)), String.Join(",", own.Select(p => p.Index)), "parts of " + file.Name);
                string content = String.Concat(own.Select(p => p.Content));
                CoreAssert.True(own.All(p => p.RunId == offer.RunId && p.LeaseEpoch == offer.LeaseEpoch) && RunnerSuiteRef.For(file.Name, content).Sha256 == file.Sha256 && Encoding.UTF8.GetByteCount(content) == file.Bytes, file.Name + " is whole");
            }
        }

        private static async Task RunsAsync(ServerHost host, CancellationToken ct)
        {
            EvaluationRequest request = new EvaluationRequest { Variants = 6, Seed = Test.Shared.KnownFlaw.FlawRunner.Seed, MaxContextTokens = 200000, Dimensions = new List<string> { _Factory } };
            using ModelHost model = await ModelHost.StartAsync(request, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            await ExecutorApiTests.TeamKeyAsync(host, model, subject, ct).ConfigureAwait(false);
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "changed", null, ct).ConfigureAwait(false);
            await ChangeAsync(host, "by hand", ct).ConfigureAwait(false);
            // An own test that is a copy of the first case, so that the model knows it too.
            TestCopyResponse copy = (await host.Viewer.PostAsync("/api/v1/templates/" + _Factory + "/copy", new { cases = "count", count = 2, factoryTests = "original" }, ct).ConfigureAwait(false)).Expect(200).As<TestCopyResponse>();
            Suite own = (await host.Admin.PostAsync("/api/v1/suites", new { name = "own on a runner", files = Array.Empty<object>() }, ct).ConfigureAwait(false)).Expect(201).As<Suite>();
            TestDetail mine = (await host.Admin.PostAsync("/api/v1/suites/" + own.Id + "/tests", new { name = "mine", definition = copy.Definition }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>();
            string[] selection = new string[] { _Factory, mine.Id };
            async Task<Run> StartAsync(string? runner)
            {
                return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, runnerId = runner, suiteIds = new string[] { own.Id }, selection, settings = ExecutorApiTests.Settings(3, 1) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            }
            Run server = await ExecutorApiTests.WaitAsync(host, (await StartAsync(null).ConfigureAwait(false)).Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            model.HoldAfter(1);
            Run first = await StartAsync(machine.Id).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => model.Held > 0, "the first run is at work", ct).ConfigureAwait(false);
            Run waiting = await StartAsync(machine.Id).ConfigureAwait(false);
            await RestoreAsync(host, ct).ConfigureAwait(false);
            (await host.Admin.DeleteAsync("/api/v1/suites/" + own.Id, ct).ConfigureAwait(false)).Expect(204);
            model.Release();
            EvaluationReport expected = await ExecutorApiTests.ReportAsync(host, server.Id, ct).ConfigureAwait(false);
            foreach (Run run in new Run[] { first, waiting })
            {
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                EvaluationReport report = await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false);
                CoreAssert.Equal(ExecutorApiTests.Scores(expected), ExecutorApiTests.Scores(report), "scores");
                CoreAssert.Equal(String.Join("\n", expected.Suites.Select(s => s.Id + " " + s.VersionKey()).Order(StringComparer.Ordinal)), String.Join("\n", report.Suites.Select(s => s.Id + " " + s.VersionKey()).Order(StringComparer.Ordinal)), "suites");
                CoreAssert.Equal(String.Join(" ", expected.Cases.Select(c => c.CaseId)), String.Join(" ", report.Cases.Select(c => c.CaseId)), "cases");
                CoreAssert.True(report.Cases.Any(c => c.Template == mine.Id) && report.Cases.Single(c => c.CaseId == _Factory + "/v0").Name == "by hand" && run.ChangesHash == server.ChangesHash, "own and changed cases");
                RunCase named = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/cases?search=by hand", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().Objects.Single();
                CoreAssert.Equal("by hand", named.CaseName, "name of the case");
            }
        }

        private static async Task OldAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await FarAsync(host, ct).ConfigureAwait(false);
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            FakeRunnerConnection link = new FakeRunnerConnection();
            await LinkAsync(host, made, link, false, ct).ConfigureAwait(false);
            await ChangeAsync(host, "for new runners", ct).ConfigureAwait(false);
            (await PostAsync(host, subject, made.RunnerId, ct).ConfigureAwait(false)).Fails(409, "noExecutor", null, null, "reason", RunnerRunExecutor.SuiteChangesReason);
            Run run = (await PostAsync(host, subject, made.RunnerId, ct, "original").ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.UntilAsync(() => Offers(link).Count > 0, "the offer of the originals", ct).ConfigureAwait(false);
            string text = RunnerProtocol.Serialize(Offers(link)[0]);
            CoreAssert.True(!text.Contains("suiteRefs", StringComparison.OrdinalIgnoreCase) && Offers(link)[0].Settings.Suites.Count == 0 && Parts(link).Count == 0, "it is as it always was: " + text);
            await EndAsync(host, made.RunnerId, Offers(link)[0], ct).ConfigureAwait(false);
            // Own tests of the old kind go inside the offer.
            object file = new { path = "own.json", content = "{\"schemaVersion\":1,\"id\":\"s-old\",\"version\":1,\"dimension\":\"ambiguity\",\"templates\":[{\"id\":\"ambiguity.old\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"requires\":[],\"prompt\":\"Six?\",\"reference\":\"42\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"n\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}]}]}" };
            string own = await SampleWorld.IdAsync(host.Admin, "suites", new { name = "old kind", files = new object[] { file } }, ct).ConfigureAwait(false);
            Run second = (await PostAsync(host, subject, made.RunnerId, ct, "original", own).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.UntilAsync(() => Offers(link).Count > 1, "the offer with an own suite", ct).ConfigureAwait(false);
            RunnerRunOffer offer = Offers(link)[1];
            CoreAssert.True(offer.RunId == second.Id && offer.Settings.Suites.Single().Content.Contains("ambiguity.old", StringComparison.Ordinal) && !RunnerProtocol.Serialize(offer).Contains("suiteRefs", StringComparison.OrdinalIgnoreCase) && Parts(link).Count == 0, "inside the offer");
            await EndAsync(host, made.RunnerId, offer, ct).ConfigureAwait(false);
            CoreAssert.True(run.FactoryTests == FactoryTestsEnum.Original, "originals");
            // A new version of the runner says that it can, and gets the run.
            FakeRunnerConnection next = new FakeRunnerConnection();
            await LinkAsync(host, made, next, true, ct).ConfigureAwait(false);
            (await PostAsync(host, subject, made.RunnerId, ct).ConfigureAwait(false)).Expect(201);
            await ExecutorApiTests.UntilAsync(() => Offers(next).Count > 0, "the offer with changes", ct).ConfigureAwait(false);
            Complete(next.Sent.ToList(), Offers(next)[0]);
            await EndAsync(host, made.RunnerId, Offers(next)[0], ct).ConfigureAwait(false);
            await RestoreAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task PartsAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await FarAsync(host, ct).ConfigureAwait(false);
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            FakeRunnerConnection link = new FakeRunnerConnection();
            await LinkAsync(host, made, link, true, ct).ConfigureAwait(false);
            // Three cases of 990,000 characters that no JSON escapes, and one whose characters take six bytes each.
            Suite own = (await host.Admin.PostAsync("/api/v1/suites", new { name = "large", files = Array.Empty<object>() }, ct).ConfigureAwait(false)).Expect(201).As<Suite>();
            object[] graders = new object[] { new { type = "constraints", checks = new object[] { new { id = "n", rule = "requiredPhrase", value = "42" } } } };
            object[] cases = new object[] { new string('x', 990000), new string('y', 990000), new string('\u00e9', 700000) }.Select(p => (object)new { prompt = (string)p, reference = "42", graders }).ToArray();
            TestDetail test = (await host.Admin.PostAsync("/api/v1/suites/" + own.Id + "/tests", new { name = "large", definition = new { dimension = "ambiguity", subDimension = "ambiguity.clear", kind = "control", casesOnly = true, cases } }, ct).ConfigureAwait(false)).Expect(201).As<TestDetail>();
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, runnerId = made.RunnerId, suiteIds = new string[] { own.Id }, selection = new string[] { test.Id }, settings = new { trials = 1, variants = 1, maxContextTokens = 2000000 } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.UntilAsync(() => Offers(link).Count > 0, "the offer", ct).ConfigureAwait(false);
            RunnerRunOffer offer = Offers(link)[0];
            CoreAssert.True(offer.RunId == run.Id && Parts(link).Count > 3 && Parts(link).All(p => Encoding.UTF8.GetByteCount(RunnerProtocol.Serialize(p)) <= RunnerProtocol.MaxSuitePartBytes), "parts: " + Parts(link).Count);
            Complete(link.Sent.ToList(), offer);
            CoreAssert.True(Encoding.UTF8.GetByteCount(RunnerProtocol.Serialize(offer)) < 100000, "the offer is small");
            await EndAsync(host, made.RunnerId, offer, ct).ConfigureAwait(false);
        }

        private static async Task BrokenAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await FarAsync(host, ct).ConfigureAwait(false);
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            int tries = 0;
            FakeRunnerConnection link = new FakeRunnerConnection { Arrives = m => m is not RunnerSuitePart || Interlocked.Increment(ref tries) > 1 };
            await LinkAsync(host, made, link, true, ct).ConfigureAwait(false);
            await ChangeAsync(host, "broken", ct).ConfigureAwait(false);
            Run run = (await PostAsync(host, subject, made.RunnerId, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.UntilAsync(() => Parts(link).Count > 0, "the first try", ct).ConfigureAwait(false);
            CoreAssert.Equal(0, Offers(link).Count, "no offer without its files");
            await ExecutorApiTests.UntilAsync(() => Offers(link).Count > 0, "the second try", ct).ConfigureAwait(false);
            Complete(link.Sent.ToList(), Offers(link)[0]);
            // The runner comes back without the run, before it answered.
            FakeRunnerConnection next = new FakeRunnerConnection();
            await LinkAsync(host, made, next, true, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => Offers(next).Count > 0, "the offer on the new link", ct).ConfigureAwait(false);
            Complete(next.Sent.ToList(), Offers(next)[0]);
            CoreAssert.Equal(run.Id, Offers(next)[0].RunId, "run");
            await EndAsync(host, made.RunnerId, Offers(next)[0], ct).ConfigureAwait(false);
            await RestoreAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task RoomAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await FarAsync(host, ct).ConfigureAwait(false);
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerSession? session = null;
            // The runner starts something else while the first file is on its way.
            FakeRunnerConnection link = new FakeRunnerConnection
            {
                Arrives = m =>
                {
                    if (m is not RunnerSuitePart || session!.Runner.Labels.Contains("told")) return true;
                    session.Runner.Labels.Add("told");
                    session.Runner.ActiveRuns = session.Runner.MaxRuns;
                    return false;
                }
            };
            session = await LinkAsync(host, made, link, true, ct).ConfigureAwait(false);
            await ChangeAsync(host, "room", ct).ConfigureAwait(false);
            (await PostAsync(host, subject, made.RunnerId, ct).ConfigureAwait(false)).Expect(201);
            await ExecutorApiTests.UntilAsync(() => Parts(link).Count > 0, "the first file", ct).ConfigureAwait(false);
            await Task.Delay(2500, ct).ConfigureAwait(false);
            CoreAssert.True(Parts(link).Count == 1 && Offers(link).Count == 0, "nothing while it is full: " + Parts(link).Count);
            session.Runner.ActiveRuns = 0;
            await ExecutorApiTests.UntilAsync(() => Offers(link).Count > 0, "the offer", ct).ConfigureAwait(false);
            Complete(link.Sent.ToList(), Offers(link)[0]);
            await EndAsync(host, made.RunnerId, Offers(link)[0], ct).ConfigureAwait(false);
            await RestoreAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            string subject = await FarAsync(host, ct).ConfigureAwait(false);
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            FakeRunnerConnection link = new FakeRunnerConnection();
            RunnerSession session = await LinkAsync(host, made, link, true, ct).ConfigureAwait(false);
            await ChangeAsync(host, "refused", ct).ConfigureAwait(false);
            Run run = (await PostAsync(host, subject, made.RunnerId, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.UntilAsync(() => Offers(link).Count > 0, "the first offer", ct).ConfigureAwait(false);
            int files = Parts(link).Count;
            RunnerRunOffer offer = Offers(link)[0];
            await hub.ReceiveAsync(session, new RunnerRunRefused { CorrelationId = offer.CorrelationId, RunId = run.Id, LeaseEpoch = offer.LeaseEpoch, Code = RunnerErrorCodes.SuiteFilesIncomplete, Reason = "a file is missing", Retryable = true }, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => Offers(link).Count > 1, "the second offer", ct).ConfigureAwait(false);
            CoreAssert.Equal(files * 2, Parts(link).Count, "all files again");
            offer = Offers(link)[1];
            Complete(link.Sent.ToList(), offer);
            await hub.ReceiveAsync(session, new RunnerRunRefused { CorrelationId = offer.CorrelationId, RunId = run.Id, LeaseEpoch = offer.LeaseEpoch, Code = RunnerErrorCodes.SuiteFilesTooLarge, Reason = "too large", Retryable = false }, ct).ConfigureAwait(false);
            Run failed = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunnerErrorCodes.SuiteFilesTooLarge, failed.ErrorCode, "reason");
            await RestoreAsync(host, ct).ConfigureAwait(false);
        }

        private static async Task ImportAsync(ServerHost host, CancellationToken ct)
        {
            EvaluationRequest request = new EvaluationRequest { Variants = 6, Seed = Test.Shared.KnownFlaw.FlawRunner.Seed, MaxContextTokens = 200000, Dimensions = new List<string> { _Factory } };
            using ModelHost model = await ModelHost.StartAsync(request, ct).ConfigureAwait(false);
            string subject = await ExecutorApiTests.SubjectAsync(host, model, ct).ConfigureAwait(false);
            await ChangeAsync(host, "imported", ct).ConfigureAwait(false);
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { _Factory }, settings = ExecutorApiTests.Settings(3, 1) }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            EvaluationReport report = await ExecutorApiTests.ReportAsync(host, run.Id, ct).ConfigureAwait(false);
            await RestoreAsync(host, ct).ConfigureAwait(false);
            // Into the other tenant, which has no changes.
            Job job = (await host.OtherAdmin.PostAsync("/api/v1/imports", Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(report)), ct).ConfigureAwait(false)).Expect(202).As<Job>();
            Run? found = null;
            for (int i = 0; i < 1200 && found?.ChangesHash == null; i++)
            {
                found = (await host.OtherViewer.GetAsync("/api/v1/runs?source=import", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Run>>().Objects.FirstOrDefault(r => r.ReportRunId == report.RunId);
                await Task.Delay(25, ct).ConfigureAwait(false);
            }
            CoreAssert.True(found != null && job.Id.Length > 0 && found.FactoryTests == FactoryTestsEnum.Changed && found.ChangedTests.Single().Id == _Factory && found.ChangedTests[0].Enabled, "the import says what was changed: " + ServerJson.Serialize(found));
            CoreAssert.Equal(run.ChangesHash, found!.ChangesHash, "the same set as here, so that its scores meet");
            TestSetInfo set = (await host.OtherViewer.GetAsync("/api/v1/analytics/test-sets", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<TestSetInfo>>().Objects.Single(t => t.Tests == found.ChangesHash);
            CoreAssert.True(set.Runs == 1 && set.ChangedTests.Single().Id == _Factory, "the set");
            foreach (string route in new string[] { "scores", "leaderboard", "test-quality", "models" })
            {
                (await host.OtherViewer.GetAsync("/api/v1/analytics/" + route + "?tests=" + found.ChangesHash, ct).ConfigureAwait(false)).Expect(200);
                CoreAssert.True(!(await host.OtherViewer.GetAsync("/api/v1/analytics/" + route, ct).ConfigureAwait(false)).Expect(200).Text.Contains(found.Id, StringComparison.Ordinal), route + " of the originals leaves it out");
            }
            CoreAssert.True((await host.OtherViewer.GetAsync("/api/v1/analytics/scores?tests=" + found.ChangesHash, ct).ConfigureAwait(false)).Expect(200).Text.Contains(found.Id, StringComparison.Ordinal), "its scores are in the filter");
        }
    }
}

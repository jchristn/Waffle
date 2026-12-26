namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Server.Support;
    using Touchstone.Core;
    using Test.Shared.Telemetry;
    using Waffle;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Server;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Runs;
    using Waffle.Telemetry;

    /// <summary>
    /// The server end of the runner protocol, message by message.
    /// </summary>
    public static class RunnerLinkApiTests
    {
        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunnerLink", "Runner protocol", kind) { Options = Options };
            suite.Add("Refused", "Links without a valid credential, version or handshake are refused", RefusedAsync);
            suite.Add("Timeout", "A link without a handshake is closed", TimeoutAsync);
            suite.Add("Replaced", "A second link closes the first, and the runner stays online", ReplacedAsync);
            suite.Add("Damaged", "Damaged and unknown messages get an error and the link stays", DamagedAsync);
            suite.Add("Heartbeat", "Heartbeats are answered and the state of the runner follows the link", HeartbeatAsync);
            suite.Add("Deliver", "Messages are stored once and in order, and a gap is not acknowledged", DeliverAsync);
            suite.Add("Codes", "Events of a runner have codes with checked values, and no error text when the run keeps no content", CodesAsync);
            suite.Add("Settings", "The offer carries every setting of a run", SettingsAsync);
            suite.Add("Stale", "Messages of older leases and of other runners are rejected", StaleAsync);
            suite.Add("Again", "A lost runCompleted and a lost offer are made good after a reconnect", AgainAsync);
            suite.Add("Lost", "A runner that lost a run gets it as a new lease, also after a pause", LostAsync);
            suite.Add("Report", "Only the report of the last attempt counts, and a missing or damaged one fails the run", ReportAsync);
            suite.Add("Trace", "The trace of the attempts that count is stored, without content when it is not wanted", TraceAsync);
            suite.Add("Clocks", "Times of a runner with a wrong clock are placed on the server's clock", ClocksAsync);
            suite.Add("Packs", "Packs are offered by the hash runners use, and their results are stored", PacksAsync);
            suite.Add("RevokedMeanwhile", "A revocation is never taken back by a link that opens, reports or ends at the same time", RevokedMeanwhileAsync);
            suite.Add("Dead", "A link that dies while it opens leaves nothing behind", DeadAsync);
            suite.Add("Log", "What a runner reports is one line in the log, without secrets and not longer than needed", LogAsync);
            suite.Add("RevokedMachine", "A runner whose credential is revoked ends by itself", RevokedMachineAsync);
            suite.Add("Revoked", "Revoking a runner tells it, closes its link and fails its run", RevokedAsync);
            return suite.Build();
        }

        internal static ServerOptions Options()
        {
            return new ServerOptions { RunnerLink = new RunnerLinkSettings { Away = TimeSpan.FromSeconds(1.5), Handshake = TimeSpan.FromSeconds(1), Recheck = TimeSpan.FromSeconds(0.3), Cancel = TimeSpan.FromSeconds(5), Request = TimeSpan.FromSeconds(10) } };
        }

        internal static async Task<RunnerCredential> EnrollAsync(ServerHost host, CancellationToken ct)
        {
            return await RunnerApiTests.EnrollAsync(host, await RunnerApiTests.TokenAsync(host, "raw " + Guid.NewGuid().ToString("N"), ct).ConfigureAwait(false), ct).ConfigureAwait(false);
        }

        internal static async Task<Run> CreateAsync(ServerHost host, string runnerId, CancellationToken ct, object? settings = null)
        {
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "raw " + Guid.NewGuid().ToString("N"), access = "api", provider = "openai", endpoint = "http://127.0.0.1:9/v1", model = "m", runnerOnly = true, inputPricePerMillionTokens = 1.5, outputPricePerMillionTokens = 2.5 }, ct).ConfigureAwait(false);
            return (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty" }, runnerId, settings = settings ?? new { trials = 1, variants = 1 } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
        }

        internal static async Task<RunnerRunOffer> TakeAsync(RawRunner link, CancellationToken ct)
        {
            RunnerRunOffer offer = await link.ReceiveAsync<RunnerRunOffer>(ct).ConfigureAwait(false);
            await link.SendAsync(new RunnerRunAccepted { CorrelationId = offer.CorrelationId, RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch }, ct).ConfigureAwait(false);
            return offer;
        }

        internal static RunnerTelemetryBatch Batch(RunnerRunOffer offer, long sequence, params RunnerRecord[] records)
        {
            return new RunnerTelemetryBatch { RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, Sequence = sequence, DeliveryId = offer.RunId + ":" + offer.LeaseEpoch + ":" + sequence, Records = records.ToList() };
        }

        private static RunnerRecord Event(long sequence, string text)
        {
            return new RunnerRecord { Attempt = 1, Sequence = sequence, Kind = "event", Data = JsonSerializer.SerializeToElement(new Dictionary<string, string> { { "event", "retry" }, { "message", text } }) };
        }

        private static RunnerRecord Sent(long sequence, string kind, object data)
        {
            return new RunnerRecord { Attempt = 1, Sequence = sequence, Kind = kind, Data = JsonSerializer.SerializeToElement(data) };
        }

        private static async Task CodesAsync(ServerHost host, CancellationToken ct)
        {
            foreach (bool content in new bool[] { true, false })
            {
                RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
                using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
                await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                Run run = await CreateAsync(host, made.RunnerId, ct, new { trials = 1, variants = 1, captureContent = content }).ConfigureAwait(false);
                RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
                Dictionary<string, object> many = Enumerable.Range(0, 60).ToDictionary(i => "p" + i, i => (object)"v");
                await DeliverAsync(link, Batch(offer, 1,
                    Sent(1, "event", new { @event = "retry", code = "requestRetried", message = "said secret-text", parameters = new { @case = "a.b#1", trial = "2", attempt = "1", maxRetries = "3", errorClass = "timeout", error = "secret-text " + new string('x', 5000) } }),
                    Sent(2, "event", new { @event = "retry", code = "requestRetried", message = "m", parameters = new { @case = "a.b#1", trial = "-1", errorClass = "<b>made up</b>", attempt = 4 } }),
                    Sent(3, "event", new { @event = "notice", code = "fromTheFuture", message = "note", parameters = new { x = "y" } }),
                    Sent(4, "event", new { @event = "notice", code = "packTrialRepeats", message = "left out", parameters = many }),
                    Sent(5, "event", new { code = 5, message = new { }, parameters = "none" }),
                    Sent(6, "trial", new { caseId = "a.b#1", trial = 1, result = new { error = "secret-text" } }),
                    Sent(7, "trial", new { trial = "one", result = new { error = "secret-text" } })), ct).ConfigureAwait(false);
                RunnerTelemetryBatch lost = Batch(offer, 2);
                lost.Lost = true;
                await DeliverAsync(link, lost, ct).ConfigureAwait(false);
                RunnerRunCompleted end = End(offer, 3, 1, RunnerRunOutcomeEnum.Failed);
                end.Reason = "it said secret-text";
                await DeliverAsync(link, end, ct).ConfigureAwait(false);
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
                ApiReply reply = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/events?maxResults=100&ordering=createdAscending", ct).ConfigureAwait(false)).Expect(200);
                List<RunEvent> events = reply.As<EnumerationResult<RunEvent>>().Objects.OrderBy(e => e.Sequence).ToList();
                CoreAssert.Equal("requestRetried,requestRetried,,packTrialRepeats,,trialFailed,trialFailed,recordsLost,runnerRunEnded", String.Join(",", events.Where(e => e.Code != "runnerState").Select(e => e.Code)), "codes");
                CoreAssert.True(events.All(e => e.Code == null || RunMessageCodes.All.Contains(e.Code)), "only codes of the contract");
                RunEvent first = events.First(e => e.Code == "requestRetried");
                CoreAssert.True(first.Parameters["case"] == "a.b#1" && first.Parameters["trial"] == "2" && first.Parameters["maxRetries"] == "3" && first.Parameters["errorClass"] == "timeout" && first.CaseId != null && first.TrialId != null, "values of a retry");
                RunEvent second = events.Last(e => e.Code == "requestRetried");
                CoreAssert.True(second.Parameters["errorClass"] == "unknown" && !second.Parameters.ContainsKey("attempt") && second.TrialId == null, "values that make no sense");
                CoreAssert.Equal(20, events.Single(e => e.Code == "packTrialRepeats").Parameters.Count, "the number of values is limited");
                CoreAssert.True(events.Where(e => e.Code == null).All(e => e.Parameters.Count == 0), "an unknown code brings no values");
                CoreAssert.Equal("failed", events.Single(e => e.Code == "runnerRunEnded").Parameters["outcome"], "outcome");
                if (content) CoreAssert.True(first.Parameters["error"].Length == 2000 && events.Count(e => e.Parameters.ContainsKey("error")) == 4, "errors are kept, and cut");
                else CoreAssert.True(!reply.Text.Contains("secret-text", StringComparison.Ordinal) && events.All(e => !e.Parameters.ContainsKey("error")), "a run without content keeps no text of an error");
            }
        }

        internal static RunnerRunCompleted End(RunnerRunOffer offer, long sequence, int attempt = 1, RunnerRunOutcomeEnum outcome = RunnerRunOutcomeEnum.Completed)
        {
            return new RunnerRunCompleted { RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, Sequence = sequence, DeliveryId = offer.RunId + ":" + offer.LeaseEpoch + ":" + sequence, Outcome = outcome, Attempt = attempt, HasReport = true, StartedUtc = DateTime.UtcNow, FinishedUtc = DateTime.UtcNow };
        }

        internal static async Task<RunnerRecord> ReportAsync(Func<Task<byte[]>> make, int attempt)
        {
            using JsonDocument document = JsonDocument.Parse(await make().ConfigureAwait(false));
            return new RunnerRecord { Attempt = attempt, Sequence = 100, Kind = "report", Data = document.RootElement.Clone() };
        }

        internal static async Task<RunnerTelemetryAck> DeliverAsync(RawRunner link, RunnerMessage message, CancellationToken ct)
        {
            await link.SendAsync(message, ct).ConfigureAwait(false);
            return await link.ReceiveAsync<RunnerTelemetryAck>(ct).ConfigureAwait(false);
        }

        private static async Task ClosedAsync(RawRunner link, int code, CancellationToken ct)
        {
            while (await link.ReceiveAsync(ct).ConfigureAwait(false) != null) continue;
            CoreAssert.Equal((int?)code, link.CloseCode, "close code");
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential one = await EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerCredential two = await EnrollAsync(host, ct).ConfigureAwait(false);
            foreach (string? credential in new string?[] { null, "wfr_wrong", two.Secret, host.Admin.Token })
            {
                using RawRunner link = await RawRunner.OpenAsync(host, one.RunnerId, credential, ct).ConfigureAwait(false);
                await link.SendAsync(RawRunner.Handshake(one.RunnerId), ct).ConfigureAwait(false);
                RunnerHandshakeAck ack = await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                CoreAssert.True(!ack.Accepted && ack.Code == RunnerErrorCodes.CredentialInvalid && ack.CorrelationId == "hello", "answer: " + ack.Code);
                await ClosedAsync(link, 1008, ct).ConfigureAwait(false);
            }
            using RawRunner unknown = await RawRunner.OpenAsync(host, "runner_unknown", one.Secret, ct).ConfigureAwait(false);
            await unknown.SendAsync(RawRunner.Handshake("runner_unknown"), ct).ConfigureAwait(false);
            CoreAssert.Equal(RunnerErrorCodes.CredentialInvalid, (await unknown.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Code, "unknown runner");
            using RawRunner later = await RawRunner.OpenAsync(host, one.RunnerId, one.Secret, ct).ConfigureAwait(false);
            await later.SendAsync(RawRunner.Handshake(one.RunnerId, null, "2.0"), ct).ConfigureAwait(false);
            CoreAssert.Equal(RunnerErrorCodes.VersionMismatch, (await later.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Code, "other version");
            using RawRunner rude = await RawRunner.OpenAsync(host, one.RunnerId, one.Secret, ct).ConfigureAwait(false);
            await rude.SendAsync(new RunnerHeartbeat { SentUtc = DateTime.UtcNow, Sequence = 1 }, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunnerErrorCodes.HandshakeRequired, (await rude.ReceiveAsync<RunnerErrorMessage>(ct).ConfigureAwait(false)).Code, "first message");
            await ClosedAsync(rude, 1008, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runners/" + two.RunnerId + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            using RawRunner revoked = await RawRunner.ConnectAsync(host, two, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunnerErrorCodes.CredentialRevoked, (await revoked.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Code, "revoked");
            CoreAssert.Equal(RunnerStateEnum.Offline, (await host.Admin.GetAsync("/api/v1/runners/" + one.RunnerId, ct).ConfigureAwait(false)).Expect(200).As<Runner>().State, "a refused link does not count");
        }

        private static async Task TimeoutAsync(ServerHost host, CancellationToken ct)
        {
            using RawRunner link = await RawRunner.OpenAsync(host, "x", "x", ct).ConfigureAwait(false);
            await ClosedAsync(link, RunnerProtocol.CloseHandshakeTimeout, ct).ConfigureAwait(false);
        }

        private static async Task ReplacedAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner first = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            CoreAssert.True((await first.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Accepted, "first");
            using RawRunner second = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            CoreAssert.True((await second.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Accepted, "second");
            await ClosedAsync(first, RunnerProtocol.CloseReplaced, ct).ConfigureAwait(false);
            await second.SendAsync(new RunnerHeartbeat { SentUtc = DateTime.UtcNow, Sequence = 5 }, ct).ConfigureAwait(false);
            CoreAssert.Equal(5L, (await second.ReceiveAsync<RunnerHeartbeatAck>(ct).ConfigureAwait(false)).Sequence, "the second link works");
            await Task.Delay(200, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunnerStateEnum.Online, (await host.Admin.GetAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Expect(200).As<Runner>().State, "the end of the first link does not take the runner offline");
        }

        private static async Task DamagedAsync(ServerHost host, CancellationToken ct)
        {
            using RawRunner link = await RawRunner.ConnectAsync(host, await EnrollAsync(host, ct).ConfigureAwait(false), ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            foreach (string text in new string[] { "{", "[]", "{\"type\":\"telemetryBatch\"}", "{\"type\":\"makeCoffee\"}" })
            {
                await link.SendTextAsync(text, ct).ConfigureAwait(false);
                CoreAssert.True((await link.ReceiveAsync<RunnerErrorMessage>(ct).ConfigureAwait(false)).Code.Length > 0, text);
            }
            await link.SendAsync(new RunnerHeartbeat { SentUtc = DateTime.UtcNow, Sequence = 1 }, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHeartbeatAck>(ct).ConfigureAwait(false);
        }

        private static async Task HeartbeatAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            using (RawRunner link = await RawRunner.ConnectAsync(host, made, ct, new RunnerActiveRun { RunId = "run_unknown", LeaseEpoch = 3 }).ConfigureAwait(false))
            {
                RunnerHandshakeAck ack = await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                CoreAssert.True(ack.Runs.Count == 1 && ack.Runs[0].RunId == "run_unknown" && ack.Runs[0].LeaseEpoch == 3 && ack.Runs[0].Action == RunnerInstructionEnum.Discard, "an unknown run is discarded");
                for (int i = 1; i <= 3; i++)
                {
                    await link.SendAsync(new RunnerHeartbeat { SentUtc = DateTime.UtcNow, Sequence = i }, ct).ConfigureAwait(false);
                    CoreAssert.Equal((long)i, (await link.ReceiveAsync<RunnerHeartbeatAck>(ct).ConfigureAwait(false)).Sequence, "answer");
                }
                Runner runner = (await host.Viewer.GetAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Expect(200).As<Runner>();
                CoreAssert.True(runner.State == RunnerStateEnum.Online && runner.MaxRuns == 1 && runner.ActiveRuns == 0 && runner.Capabilities.Contains("api") && runner.ConnectedUtc != null && runner.LastSeenUtc != null && runner.Platform == "test x", "runner while connected");
            }
            Runner gone = new Runner();
            for (int i = 0; i < 400 && gone.State != RunnerStateEnum.Offline; i++)
            {
                await Task.Delay(25, ct).ConfigureAwait(false);
                gone = (await host.Viewer.GetAsync("/api/v1/runners/" + made.RunnerId, ct).ConfigureAwait(false)).Expect(200).As<Runner>();
            }
            CoreAssert.Equal(RunnerStateEnum.Offline, gone.State, "after the link");
            List<string> events = new List<string>();
            for (int i = 0; i < 400 && events.Count < 3; i++)
            {
                // The event is written just after the state.
                await Task.Delay(25, ct).ConfigureAwait(false);
                events = (await host.Viewer.GetAsync("/api/v1/runners/" + made.RunnerId + "/events?ordering=createdAscending", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunnerEvent>>().Objects.Select(e => e.EventType).ToList();
            }
            CoreAssert.Equal("enrolled,connected,disconnected", String.Join(",", events), "events");
        }

        private static async Task DeliverAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            Run run = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
            CoreAssert.True(offer.RunId == run.Id && offer.LeaseEpoch >= 1 && offer.Subject.Model == "m" && offer.Settings.Seed == run.Seed && offer.Settings.Dimensions.Single() == "honesty" && offer.Settings.Trials == 1, "offer");

            CoreAssert.Equal(1L, (await DeliverAsync(link, Batch(offer, 1, Event(1, "first")), ct).ConfigureAwait(false)).Sequence, "first");
            RunnerTelemetryAck gap = await DeliverAsync(link, Batch(offer, 3, Event(3, "third")), ct).ConfigureAwait(false);
            CoreAssert.True(gap.Accepted && gap.Sequence == 1, "a gap acknowledges the last number before it");
            CoreAssert.Equal(1L, (await DeliverAsync(link, Batch(offer, 1, Event(1, "first")), ct).ConfigureAwait(false)).Sequence, "a repeated message");
            CoreAssert.Equal(2L, (await DeliverAsync(link, Batch(offer, 2, Event(2, "second")), ct).ConfigureAwait(false)).Sequence, "second");
            CoreAssert.Equal(3L, (await DeliverAsync(link, Batch(offer, 3, Event(3, "third")), ct).ConfigureAwait(false)).Sequence, "third");
            CoreAssert.Equal(3L, (await DeliverAsync(link, Batch(offer, 2, Event(2, "second")), ct).ConfigureAwait(false)).Sequence, "an old one again");
            List<string?> seen = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/events?maxResults=100&ordering=createdAscending", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunEvent>>().Objects.Where(e => e.Kind == "retry").OrderBy(e => e.Sequence).Select(e => (string?)e.Message).ToList();
            CoreAssert.Equal("first,second,third", String.Join(",", seen), "each event once, in order");

            // A report in parts, as the runner sends large ones.
            long sequence = 4;
            foreach (RunnerRecord part in RunnerRecordAssembler.Split(await ReportAsync(TestReports.GoodAsync, 1).ConfigureAwait(false), 65536))
                CoreAssert.Equal(sequence, (await DeliverAsync(link, Batch(offer, sequence++, part), ct).ConfigureAwait(false)).Sequence, "part");
            CoreAssert.True(sequence > 5, "the report was split");
            RunnerRunCompleted end = End(offer, sequence);
            end.DroppedRecords = 7;
            end.TelemetryComplete = false;
            CoreAssert.Equal(sequence, (await DeliverAsync(link, end, ct).ConfigureAwait(false)).Sequence, "end");
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.Complete && done.OverallScore > 0 && done.RunnerId == made.RunnerId && done.DroppedRecords == 7 && !done.TelemetryComplete, "run");
            CoreAssert.True((await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/cases", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<RunCase>>().TotalRecords > 0, "cases");
            CoreAssert.Equal(0L, await ExecutorApiTests.JournalAsync(host, run.Id, ct).ConfigureAwait(false), "nothing is left of the delivery");
        }

        private static async Task SettingsAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            // Each value differs from the others and from every default, so a missing or swapped one shows.
            Dictionary<string, object> plain = new Dictionary<string, object>
            {
                { "seed", 4711 }, { "trials", 2 }, { "variants", 3 }, { "minCases", 4 }, { "minCasesPerSubDimension", 5 }, { "maxVariantsPerTemplate", 6 }, { "attemptTimeoutSeconds", 61 }, { "firstOutputTimeoutSeconds", 62 },
                { "idleTimeoutSeconds", 63 }, { "trialTimeoutSeconds", 640 }, { "stepTimeoutSeconds", 6500 }, { "runTimeoutSeconds", 66000 }, { "onTrialTimeout", "fail" }, { "temperature", 0.25 }, { "topP", 0.5 }, { "maxTokens", 700 },
                { "reasoningEffort", "low" }, { "samplingSeed", 71 }, { "maxToolIterations", 7 }, { "maxContextTokens", 72000 }, { "maxRetries", 8 }, { "retryBaseDelayMs", 9 }, { "maxErrorRate", 0.75 }, { "stopAfterIdenticalErrors", 11 },
                { "concurrency", 12 }, { "requestsPerMinute", 13 }, { "pauseBetweenTrialsMs", 14 }, { "votes", 5 }, { "votePolicy", "unanimous" }, { "streaming", "on" }, { "toolMode", "native" }
            };
            Dictionary<string, object> settings = new Dictionary<string, object>(plain) { { "limits", new { maxTokens = 15000, maxRequests = 16000, maxCostUsd = 17.5 } } };
            Run run = await CreateAsync(host, made.RunnerId, ct, settings).ConfigureAwait(false);
            RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
            JsonElement sent = JsonDocument.Parse(RunnerProtocol.Serialize(offer)).RootElement.GetProperty("settings");
            foreach (KeyValuePair<string, object> item in plain) CoreAssert.Equal(JsonSerializer.Serialize(item.Value), sent.TryGetProperty(item.Key, out JsonElement value) ? value.GetRawText() : "missing", item.Key);
            CoreAssert.True(offer.Settings.MaxTokensTotal == 15000 && offer.Settings.MaxRequests == 16000 && offer.Settings.MaxCostUsd == 17.5m && offer.Settings.InputPerMillionTokens == 1.5m && offer.Settings.OutputPerMillionTokens == 2.5m, "limits and prices");
            await link.SendAsync(new RunnerRunRefused { RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, Code = "unsupported" }, ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
        }

        private static async Task StaleAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerCredential other = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            using RawRunner thief = await RawRunner.ConnectAsync(host, other, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            Run run = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
            RunnerTelemetryAck stolen = await DeliverAsync(thief, Batch(offer, 1, Event(1, "x")), ct).ConfigureAwait(false);
            CoreAssert.True(!stolen.Accepted && stolen.Code == RunnerErrorCodes.StaleLease, "another runner cannot deliver");
            foreach (long epoch in new long[] { offer.LeaseEpoch + 1, offer.LeaseEpoch + 99 })
            {
                RunnerTelemetryBatch batch = Batch(offer, 1, Event(1, "x"));
                batch.LeaseEpoch = epoch;
                batch.DeliveryId = offer.RunId + ":" + epoch + ":1";
                CoreAssert.True(!(await DeliverAsync(link, batch, ct).ConfigureAwait(false)).Accepted, "lease " + epoch);
            }
            await thief.SendAsync(new RunnerRunRefused { RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, Code = "unsupported" }, ct).ConfigureAwait(false);

            // The run ends and is continued, which starts a new lease.
            CoreAssert.True((await DeliverAsync(link, End(offer, 1, outcome: RunnerRunOutcomeEnum.Failed), ct).ConfigureAwait(false)).Accepted, "a failure is delivered");
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            RunnerRunOffer again = await TakeAsync(link, ct).ConfigureAwait(false);
            CoreAssert.True(again.RunId == run.Id && again.LeaseEpoch > offer.LeaseEpoch, "a higher number");
            CoreAssert.Equal(RunnerErrorCodes.StaleLease, (await DeliverAsync(link, Batch(offer, 2, Event(2, "late")), ct).ConfigureAwait(false)).Code, "the old lease");
            CoreAssert.Equal(1L, (await DeliverAsync(link, Batch(again, 1, Event(1, "new")), ct).ConfigureAwait(false)).Sequence, "the new lease starts at 1");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            CoreAssert.Equal(run.Id, (await link.ReceiveAsync<RunnerRunCancel>(ct).ConfigureAwait(false)).RunId, "cancel");
            await DeliverAsync(link, End(again, 2, outcome: RunnerRunOutcomeEnum.Cancelled), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
        }

        private static async Task AgainAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            Run run;
            RunnerRunOffer offer;
            using (RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                run = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                offer = await link.ReceiveAsync<RunnerRunOffer>(ct).ConfigureAwait(false);
            }
            // The offer got lost: the runner does not name the run, so it gets the same lease again.
            using (RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                RunnerRunOffer second = await TakeAsync(link, ct).ConfigureAwait(false);
                CoreAssert.True(second.RunId == offer.RunId && second.LeaseEpoch == offer.LeaseEpoch, "the same lease");
                await DeliverAsync(link, Batch(offer, 1, Event(1, "one")), ct).ConfigureAwait(false);
            }
            // The runner holds it now, so it hears where to go on and gets no offer.
            using (RawRunner link = await RawRunner.ConnectAsync(host, made, ct, new RunnerActiveRun { RunId = run.Id, LeaseEpoch = offer.LeaseEpoch, State = RunnerRunStateEnum.Running, LastSequence = 4 }).ConfigureAwait(false))
            {
                RunnerRunInstruction what = (await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Runs.Single();
                CoreAssert.True(what.Action == RunnerInstructionEnum.Continue && what.LastSequence == 1, "continue after " + what.LastSequence);
                await DeliverAsync(link, Batch(offer, 2, await ReportAsync(TestReports.GoodAsync, 1).ConfigureAwait(false)), ct).ConfigureAwait(false);
                await link.SendAsync(End(offer, 3), ct).ConfigureAwait(false);
                RunnerMessage? next = await link.ReceiveAsync(ct).ConfigureAwait(false);
                CoreAssert.True(next is RunnerTelemetryAck, "no second offer: " + next?.Type);
            }
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            using RawRunner last = await RawRunner.ConnectAsync(host, made, ct, new RunnerActiveRun { RunId = run.Id, LeaseEpoch = offer.LeaseEpoch, Finished = true, LastSequence = 3 }).ConfigureAwait(false);
            RunnerInstructionEnum action = (await last.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Runs.Single().Action;
            CoreAssert.True(action == RunnerInstructionEnum.Discard, "a run whose results are stored may go: " + action);
        }

        internal static RunnerRunStateMessage State(RunnerRunOffer offer, long sequence, RunnerRunStateEnum state)
        {
            return new RunnerRunStateMessage { RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, Sequence = sequence, DeliveryId = offer.RunId + ":" + offer.LeaseEpoch + ":" + sequence, State = state, Attempt = 1, AtUtc = DateTime.UtcNow };
        }

        private static async Task LostAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            Run run;
            RunnerRunOffer offer;
            using (RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                run = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                offer = await TakeAsync(link, ct).ConfigureAwait(false);
                await DeliverAsync(link, State(offer, 1, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
            }
            RunnerRunOffer second;
            using (RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                second = await TakeAsync(link, ct).ConfigureAwait(false);
                CoreAssert.True(second.RunId == run.Id && second.LeaseEpoch > offer.LeaseEpoch, "a new lease while running");
                CoreAssert.Equal(1L, (await DeliverAsync(link, State(second, 1, RunnerRunStateEnum.Running), ct).ConfigureAwait(false)).Sequence, "it counts from 1");
                (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
                await link.ReceiveAsync<RunnerRunPause>(ct).ConfigureAwait(false);
                await DeliverAsync(link, State(second, 2, RunnerRunStateEnum.Paused), ct).ConfigureAwait(false);
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            }
            using RawRunner last = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            await last.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            RunnerRunOffer third = await TakeAsync(last, ct).ConfigureAwait(false);
            CoreAssert.True(third.LeaseEpoch > second.LeaseEpoch, "a new lease after the pause");
            await DeliverAsync(last, Batch(third, 1, await ReportAsync(TestReports.GoodAsync, 1).ConfigureAwait(false)), ct).ConfigureAwait(false);
            await DeliverAsync(last, End(third, 2), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
        }

        private static async Task ReportAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            Run run = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
            await DeliverAsync(link, Batch(offer, 1, await ReportAsync(TestReports.WorseAsync, 1).ConfigureAwait(false)), ct).ConfigureAwait(false);
            await DeliverAsync(link, Batch(offer, 2, await ReportAsync(TestReports.GoodAsync, 2).ConfigureAwait(false)), ct).ConfigureAwait(false);
            await DeliverAsync(link, End(offer, 3, 2), ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            string scores = ExecutorApiTests.Scores(await ExecutorApiTests.ReportAsync(host, done.Id, ct).ConfigureAwait(false));
            CoreAssert.Equal(ExecutorApiTests.Scores(TestReports.Parse(await TestReports.GoodAsync().ConfigureAwait(false))), scores, "the last attempt");
            CoreAssert.True(scores != ExecutorApiTests.Scores(TestReports.Parse(await TestReports.WorseAsync().ConfigureAwait(false))), "the attempts differ");

            RunnerRecord damaged = new RunnerRecord { Attempt = 1, Sequence = 1, Kind = "report", Data = JsonSerializer.SerializeToElement(new { hello = "world" }) };
            RunnerRecord half = RunnerRecordAssembler.Split(await ReportAsync(TestReports.GoodAsync, 1).ConfigureAwait(false), 1024)[0];
            foreach (RunnerRecord? record in new RunnerRecord?[] { null, damaged, half })
            {
                Run bad = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                RunnerRunOffer next = await TakeAsync(link, ct).ConfigureAwait(false);
                await DeliverAsync(link, record == null ? Batch(next, 1) : Batch(next, 1, record), ct).ConfigureAwait(false);
                await DeliverAsync(link, End(next, 2), ct).ConfigureAwait(false);
                CoreAssert.Equal("reportInvalid", (await ExecutorApiTests.WaitAsync(host, bad.Id, RunStateEnum.Failed, ct).ConfigureAwait(false)).ErrorCode, "code");
            }
        }

        internal static async Task<List<RunnerRecord>> TraceRecordsAsync(int attempt)
        {
            MemoryTelemetrySink sink = new MemoryTelemetrySink();
            await TelemetryScript.RunAsync(new TelemetryOptions { Level = TelemetryLevelEnum.Full, CaptureContent = true, Transcripts = TranscriptRetentionEnum.All }, sink, note: TracingExecutor.Note).ConfigureAwait(false);
            long sequence = 0;
            return sink.Records().Select(r =>
            {
                using JsonDocument document = JsonDocument.Parse(TelemetryJson.ToText(r));
                return new RunnerRecord { Attempt = attempt, Sequence = ++sequence, Kind = RunnerTelemetrySink.RecordKind, Data = document.RootElement.Clone() };
            }).ToList();
        }

        private static async Task TraceAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            foreach (bool content in new bool[] { true, false })
            {
                Run run = await CreateAsync(host, made.RunnerId, ct, new { trials = 1, variants = 1, captureContent = content }).ConfigureAwait(false);
                RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
                CoreAssert.Equal(content, offer.CaptureContent, "the runner is told");
                long sequence = 1;
                await DeliverAsync(link, State(offer, sequence++, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
                List<RunnerRecord> first = await TraceRecordsAsync(1).ConfigureAwait(false);
                RunnerRecord stray = new RunnerRecord { Attempt = 1, Sequence = 900, Kind = RunnerTelemetrySink.RecordKind, Data = JsonSerializer.SerializeToElement(new { kind = "Turn", sequence = "no number" }) };
                await DeliverAsync(link, Batch(offer, sequence++, first.Take(20).Append(stray).ToArray()), ct).ConfigureAwait(false);
                await DeliverAsync(link, State(offer, sequence++, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
                foreach (RunnerRecord[] part in (await TraceRecordsAsync(2).ConfigureAwait(false)).Chunk(40)) await DeliverAsync(link, Batch(offer, sequence++, part), ct).ConfigureAwait(false);
                byte[] report = Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(await TracingExecutor.ReportAsync(content).ConfigureAwait(false)));
                await DeliverAsync(link, Batch(offer, sequence++, await ReportAsync(() => Task.FromResult(report), 2).ConfigureAwait(false)), ct).ConfigureAwait(false);
                await DeliverAsync(link, End(offer, sequence, 2), ct).ConfigureAwait(false);
                Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                CoreAssert.True(done.TelemetryComplete, "the damaged record belonged to an attempt that was given up");
                CoreAssert.Equal(TraceApiTests.Expected(4, 20, 22), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows");
                IReadOnlyList<Payload> stored = (await host.Server.Services.Database.Payloads.EnumerateAsync(Waffle.Server.Core.Database.TenantScope.All, new EnumerationQuery { MaxResults = 1000 }, true, ct).ConfigureAwait(false)).Objects;
                CoreAssert.True(stored.Count > 0 || !content, "content is stored");
                string turns = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/turns?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).Text;
                CoreAssert.Equal(content, turns.Contains("PayloadId\":\"", StringComparison.Ordinal), "turns point to content: " + turns.Substring(0, Math.Min(600, turns.Length)));
            }
        }

        private static async Task ClocksAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            // Three days behind, three days ahead, and a clock that jumps to the end of the calendar during the run.
            foreach (int hours in new int[] { -72, 72, 0 })
            {
                TimeSpan skew = TimeSpan.FromHours(hours);
                RunnerHandshake hello = RawRunner.Handshake(made.RunnerId);
                hello.SentUtc = DateTime.UtcNow + skew;
                using RawRunner link = await RawRunner.OpenAsync(host, made.RunnerId, made.Secret, ct).ConfigureAwait(false);
                await link.SendAsync(hello, ct).ConfigureAwait(false);
                await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                DateTime before = DateTime.UtcNow;
                Run run = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
                await Task.Delay(400, ct).ConfigureAwait(false);
                await link.SendAsync(new RunnerHeartbeat { Sequence = 1, SentUtc = DateTime.UtcNow + skew }, ct).ConfigureAwait(false);
                MemoryTelemetrySink sink = new MemoryTelemetrySink();
                await TelemetryScript.RunAsync(new TelemetryOptions { Level = TelemetryLevelEnum.Full }, sink, note: "x").ConfigureAwait(false);
                DateTime now = DateTime.UtcNow;
                List<RunnerRecord> records = new List<RunnerRecord>();
                foreach (TelemetryRecord record in sink.Records())
                {
                    record.StartUtc = hours == 0 ? new DateTime(9999, 12, 31, 0, 0, 0, DateTimeKind.Utc) : now + skew;
                    record.OffsetMs = 1;
                    using JsonDocument document = JsonDocument.Parse(TelemetryJson.ToText(record));
                    records.Add(new RunnerRecord { Attempt = 2, Sequence = records.Count + 1, Kind = RunnerTelemetrySink.RecordKind, Data = document.RootElement.Clone() });
                }
                long sequence = 1;
                foreach (RunnerRecord[] part in records.Chunk(40)) await DeliverAsync(link, Batch(offer, sequence++, part), ct).ConfigureAwait(false);
                byte[] report = Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(await TracingExecutor.ReportAsync(true).ConfigureAwait(false)));
                await DeliverAsync(link, Batch(offer, sequence++, await ReportAsync(() => Task.FromResult(report), 2).ConfigureAwait(false)), ct).ConfigureAwait(false);
                await DeliverAsync(link, End(offer, sequence, 2), ct).ConfigureAwait(false);
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                double most = (DateTime.UtcNow - before).TotalMilliseconds;
                List<Turn> turns = (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + "/turns?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Turn>>().Objects;
                CoreAssert.True(turns.Count == 4 && turns.All(t => t.StartOffsetMs >= 300 && t.StartOffsetMs <= most), hours + " hours: " + String.Join(",", turns.Select(t => t.StartOffsetMs)) + " of " + most);
            }
        }

        private static async Task PacksAsync(ServerHost host, CancellationToken ct)
        {
            List<object> files = new List<object> { new { path = "waffle-pack.json", content = SampleWorld.PackDocument }, new { path = "t1/task.md", content = "do\r\nit \u00e4" }, new { path = "t1/data.bin", content = Convert.ToBase64String(new byte[] { 0, 1, 255 }), encoding = "base64" } };
            string pack = await SampleWorld.IdAsync(host.Admin, "packs", new { name = "runner pack", files }, ct).ConfigureAwait(false);
            string hash = RunnerPackFiles.Sha256(TaskPackLoader.FromFiles(new Dictionary<string, byte[]> { { "waffle-pack.json", Encoding.UTF8.GetBytes(SampleWorld.PackDocument) }, { "t1/task.md", Encoding.UTF8.GetBytes("do\r\nit \u00e4") }, { "t1/data.bin", new byte[] { 0, 1, 255 } } }));
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "packed command", access = "command", command = "agent" }, ct).ConfigureAwait(false);
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            object body = new { subjectId = subject, selection = new string[] { "honesty" }, runnerId = made.RunnerId, packIds = new string[] { pack } };
            RunnerHandshake hello = RawRunner.Handshake(made.RunnerId);
            hello.Capabilities.AddRange(new string[] { RunnerCapabilities.Command, RunnerCapabilities.Packs });
            hello.Commands.Add("agent");
            using (RawRunner without = await RawRunner.OpenAsync(host, made.RunnerId, made.Secret, ct).ConfigureAwait(false))
            {
                await without.SendAsync(hello, ct).ConfigureAwait(false);
                await without.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                await without.SendAsync(new RunnerHeartbeat { Sequence = 1, SentUtc = DateTime.UtcNow }, ct).ConfigureAwait(false);
                await without.ReceiveAsync<RunnerHeartbeatAck>(ct).ConfigureAwait(false);
                CoreAssert.Equal("packNotAllowed", (string?)(await host.Admin.PostAsync("/api/v1/runs", body, ct).ConfigureAwait(false)).Fails(409, "noExecutor").Parameters["reason"], "a pack the owner did not approve");
            }
            hello.Packs.Add(new RunnerPackRef { Name = "any name", Sha256 = hash });
            using RawRunner link = await RawRunner.OpenAsync(host, made.RunnerId, made.Secret, ct).ConfigureAwait(false);
            await link.SendAsync(hello, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            // The answer to the handshake comes before the server has noted the runner, the one to a heartbeat after it.
            await link.SendAsync(new RunnerHeartbeat { Sequence = 1, SentUtc = DateTime.UtcNow }, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHeartbeatAck>(ct).ConfigureAwait(false);
            Run run = (await host.Admin.PostAsync("/api/v1/runs", body, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            RunnerRunOffer offer = await TakeAsync(link, ct).ConfigureAwait(false);
            CoreAssert.True(offer.Packs.Single().Sha256 == hash && offer.Subject.Command == "agent", "offer");
            PackEvaluation results = new PackEvaluation { PlannedTrials = 1 };
            PackTaskSummary task = new PackTaskSummary { Task = "t1" };
            task.Trials.Add(new Waffle.Packs.TaskResult { Pack = "p", Task = "t1", Trial = 0, Outcome = TaskOutcomeEnum.Passed, Score = 1, Reason = "good", SubjectMs = 20, GradingMs = 5 });
            results.Packs.Add(new PackResult { Id = "p", Name = "Pack", ContentHash = "sha256:" + hash, Tasks = new List<PackTaskSummary> { task } });
            using JsonDocument document = JsonDocument.Parse(JsonSerializer.Serialize(results, PackJsonContext.Default.PackEvaluation));
            await DeliverAsync(link, Batch(offer, 1, new RunnerRecord { Attempt = 1, Sequence = 1, Kind = "packs", Data = document.RootElement.Clone() }), ct).ConfigureAwait(false);
            await DeliverAsync(link, End(offer, 2), ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            Waffle.Server.Core.Models.TaskResult row = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/tasks", ct).ConfigureAwait(false)).Expect(200).As<EnumerationResult<Waffle.Server.Core.Models.TaskResult>>().Objects.Single();
            CoreAssert.True(done.Complete && row.PackId == pack && row.PackName == "Pack" && row.Task == "t1" && row.TrialNumber == 1 && row.Outcome == "passed" && row.Score == 1 && row.DurationMs == 25 && row.Reason == "good", "row: " + row.Outcome + " " + row.PackId);
        }

        private static RunnerHandshake Shake(RunnerCredential made)
        {
            return new RunnerHandshake { RunnerId = made.RunnerId, ProtocolVersion = RunnerProtocol.Version, WaffleVersion = "0.2.0" };
        }

        private static async Task<Runner> StoredAsync(ServerHost host, string id, CancellationToken ct)
        {
            return (await host.Server.Services.Database.Runners.ReadAsync(Waffle.Server.Core.Database.TenantScope.All, id, ct).ConfigureAwait(false))!;
        }

        private static async Task RevokedMeanwhileAsync(ServerHost host, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            // The credential was good when it was checked, and is revoked before the link is stored.
            FakeRunnerConnection late = new FakeRunnerConnection(async m =>
            {
                if (m is RunnerHandshakeAck) (await host.Admin.PostAsync("/api/v1/runners/" + made.RunnerId + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            });
            CoreAssert.True(await hub.ConnectAsync(late, Shake(made), made.Secret, "0.2.0", ct).ConfigureAwait(false) == null, "no session");
            CoreAssert.True(late.Sent.Last() is RunnerCredentialRevoked && hub.Find(made.RunnerId) == null, "the runner is told");
            CoreAssert.Equal(RunnerStateEnum.Revoked, (await StoredAsync(host, made.RunnerId, ct).ConfigureAwait(false)).State, "after a link that opened");

            Waffle.Server.ServerServices services = host.Server.Services;
            Waffle.Server.Core.Database.IDatabase slow = PausingDatabase.Around(services.Database);
            RunnerHub other = new RunnerHub(slow, services.RunnerHub.Leases, services.Events, services.Logging, services.RunnerHub.Times);
            Waffle.Server.Core.Services.RunnerService service = new Waffle.Server.Core.Services.RunnerService(services.Database, new Waffle.Server.Core.Services.ChangeLog(services.Audit, services.Events), other, services.Audit, new Waffle.Server.Core.Security.LoginLimiter(new Waffle.Server.Core.Settings.SecuritySettings()));
            Waffle.Server.Core.Services.Caller caller = (await services.Auth.AuthenticateAsync(name => name.Equals("authorization", StringComparison.OrdinalIgnoreCase) ? "Bearer " + host.Admin.Token : null, new Waffle.Server.Core.Services.RequestInfo(), ct).ConfigureAwait(false))!;
            foreach (string what in new string[] { "heartbeat", "disconnect" })
            {
                RunnerCredential busy = await EnrollAsync(host, ct).ConfigureAwait(false);
                RunnerSession session = (await other.ConnectAsync(new FakeRunnerConnection(), Shake(busy), busy.Secret, "0.2.0", ct).ConfigureAwait(false))!;
                Task revoking = Task.CompletedTask;
                bool held = false;
                // The row was read as online. The revocation gets half a second to come between, and has to wait for its turn.
                PausingDatabase.HoldNext(slow, "Runners", async () =>
                {
                    held = true;
                    revoking = Task.Run(() => service.RevokeAsync(caller, busy.RunnerId, ct), ct);
                    await Task.WhenAny(revoking, Task.Delay(500, ct)).ConfigureAwait(false);
                });
                if (what == "heartbeat") await other.ReceiveAsync(session, new RunnerHeartbeat { Sequence = 1, SentUtc = DateTime.UtcNow, ActiveRuns = new List<RunnerActiveRun> { new RunnerActiveRun { RunId = "run_x", LeaseEpoch = 1 } } }, ct).ConfigureAwait(false);
                else await other.DisconnectAsync(session).ConfigureAwait(false);
                await revoking.ConfigureAwait(false);
                Runner after = await StoredAsync(host, busy.RunnerId, ct).ConfigureAwait(false);
                CoreAssert.True(held && after.State == RunnerStateEnum.Revoked && after.RevokedUtc != null, "after a " + what + ": " + held + " " + after.State);
            }
        }

        private static async Task DeadAsync(ServerHost host, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            FakeRunnerConnection first = new FakeRunnerConnection();
            RunnerSession old = (await hub.ConnectAsync(first, Shake(made), made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
            CoreAssert.True(hub.Find(made.RunnerId) == old, "the first link");
            using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(ct);
            FakeRunnerConnection dying = new FakeRunnerConnection(m => source.CancelAsync());
            bool ended = false;
            try
            {
                await hub.ConnectAsync(dying, Shake(made), made.Secret, "0.2.0", source.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is OperationCanceledException || e is Waffle.Server.Core.Errors.ServerException)
            {
                ended = true;
            }
            CoreAssert.True(ended && hub.Find(made.RunnerId) == null, "no dead link stays");
            CoreAssert.Equal(RunnerProtocol.CloseReplaced, first.Closed.Single(), "the link it replaced is closed all the same");
            CoreAssert.Equal(RunnerStateEnum.Offline, (await StoredAsync(host, made.RunnerId, ct).ConfigureAwait(false)).State, "state");
            CoreAssert.True(await hub.ConnectAsync(new FakeRunnerConnection(), Shake(made), made.Secret, "0.2.0", ct).ConfigureAwait(false) != null, "the next link works");
            CoreAssert.Equal(RunnerStateEnum.Online, (await StoredAsync(host, made.RunnerId, ct).ConfigureAwait(false)).State, "state");
        }

        private static async Task LogAsync(ServerHost host, CancellationToken ct)
        {
            string folder = System.IO.Path.Combine(host.Folder, "runner-log");
            System.IO.Directory.CreateDirectory(folder);
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            Waffle.Server.ServerServices services = host.Server.Services;
            SyslogLogging.LoggingModule logging = new SyslogLogging.LoggingModule();
            await using (logging.ConfigureAwait(false))
            {
                logging.Settings.EnableConsole = false;
                logging.Settings.LogFilename = System.IO.Path.Combine(folder, "log.txt");
                logging.Settings.FileLogging = SyslogLogging.FileLoggingMode.SingleLogFile;
                RunnerHub hub = new RunnerHub(services.Database, services.RunnerHub.Leases, services.Events, logging, services.RunnerHub.Times);
                RunnerSession session = (await hub.ConnectAsync(new FakeRunnerConnection(), Shake(made), made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
                await hub.ReceiveAsync(session, new RunnerErrorMessage { Code = "x\ny", Message = "first\r\nforged line\u2028 Bearer " + made.Secret + " " + made.Secret + new string('z', 5000) + "END" }, ct).ConfigureAwait(false);
                await hub.DisconnectAsync(session).ConfigureAwait(false);
            }
            string[] lines = System.IO.Directory.GetFiles(folder).SelectMany(f => System.IO.File.ReadAllLines(f)).Where(l => l.Length > 0).ToArray();
            string line = lines.Single(l => l.Contains("reports", StringComparison.Ordinal));
            CoreAssert.True(line.Contains("x y: first  forged line", StringComparison.Ordinal) && !lines.Any(l => l.StartsWith("forged", StringComparison.Ordinal)), "one line: " + line);
            CoreAssert.True(!String.Concat(lines).Contains(made.Secret, StringComparison.Ordinal), "no credential");
            CoreAssert.True(line.Length < 1300 && !line.Contains("END", StringComparison.Ordinal), "length: " + line.Length);
        }

        private static async Task RevokedAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await RawRunner.ConnectAsync(host, made, ct).ConfigureAwait(false);
            await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            Run run = await CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            await TakeAsync(link, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runners/" + made.RunnerId + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            await link.ReceiveAsync<RunnerCredentialRevoked>(ct).ConfigureAwait(false);
            await ClosedAsync(link, RunnerProtocol.CloseCredentialRevoked, ct).ConfigureAwait(false);
            CoreAssert.Equal(RunnerErrorCodes.CredentialRevoked, (await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false)).ErrorCode, "code");

            // Without the message to the link, the check finds it.
            RunnerCredential quiet = await EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner second = await RawRunner.ConnectAsync(host, quiet, ct).ConfigureAwait(false);
            await second.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            // The server stores the link after it answered. This test writes past the hub, so it must not write at the same time.
            Runner stored = await StoredAsync(host, quiet.RunnerId, ct).ConfigureAwait(false);
            for (; stored.State != RunnerStateEnum.Online; stored = await StoredAsync(host, quiet.RunnerId, ct).ConfigureAwait(false)) await Task.Delay(10, ct).ConfigureAwait(false);
            stored.State = RunnerStateEnum.Revoked;
            await host.Server.Services.Database.Runners.UpdateAsync(stored, ct).ConfigureAwait(false);
            await second.ReceiveAsync<RunnerCredentialRevoked>(ct).ConfigureAwait(false);
            await ClosedAsync(second, RunnerProtocol.CloseCredentialRevoked, ct).ConfigureAwait(false);
        }

        private static async Task RevokedMachineAsync(ServerHost host, CancellationToken ct)
        {
            await using RunnerMachine machine = await RunnerMachine.StartAsync(host, "leaving", new ScriptedRunnerExecutor(), ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runners/" + machine.Id + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            CoreAssert.Equal(RunnerErrorCodes.CredentialRevoked, await machine.EndedAsync().ConfigureAwait(false), "the runner ends instead of trying forever");
        }
    }
}

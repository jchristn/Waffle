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
    using Test.Shared.Telemetry;
    using Touchstone.Core;
    using Waffle.Reporting;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Protocol;
    using Waffle.Server;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runners;

    /// <summary>
    /// The trace of a run on a runner while the run is running.
    /// </summary>
    public static class RunnerTraceApiTests
    {
        private static readonly string[] _Lists = new string[] { "phases", "cases", "trials", "sessions", "turns", "requests", "attempts", "tool-calls", "commands", "file-changes", "harness-events", "checks", "judge-votes", "performance/samples" };

        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunnerTrace", "Live trace of a runner", kind) { Options = Options };
            suite.Add("Live", "Records become rows while the run is running, with and without content", LiveAsync);
            suite.Add("Restart", "A server that restarts reads the trace again and changes nothing in it", RestartAsync);
            suite.Add("Again", "Rows that are stored are not written again after a restart, also in a run that started over", AgainAsync);
            suite.Add("Pause", "A paused run keeps its trace, and it grows when the run goes on", PauseAsync);
            suite.Add("GivenUp", "Rows of an attempt that is given up go away, with their content", GivenUpAsync);
            suite.Add("Lost", "Rows of a run that its runner lost go away before it starts over", LostAsync);
            suite.Add("Refused", "A record that cannot be stored is counted, and the others are stored", RefusedAsync);
            suite.Add("Cancelled", "A run cancelled while its runner is away keeps what came, and nothing is left of the delivery later", (host, ct) => CancelledAsync(host, false, ct));
            suite.Add("CancelledWaiting", "A run cancelled while it waits for its runner is said to have gaps too, and no step of it runs on", (host, ct) => CancelledAsync(host, true, ct));
            suite.Add("Revoked", "A run whose runner is revoked keeps the trace that came", RevokedAsync);
            suite.Add("Outage", "A run outlives a time without database", OutageAsync);
            suite.Add("Content", "A run without content keeps no text of a report or a reason", ContentAsync);
            return suite.Build();
        }

        private static ServerOptions Options()
        {
            ServerOptions ret = RunnerLinkApiTests.Options();
            ret.Executors[1] = services => new RunnerRunExecutor(FaultyDatabase.Around(services.Database), services.RunnerHub, services.Subjects, services.Catalog);
            return ret;
        }

        private static async Task<string> RowsAsync(ServerHost host, string run, CancellationToken ct)
        {
            StringBuilder ret = new StringBuilder();
            foreach (string list in _Lists)
            {
                JsonElement rows = (await host.Admin.GetAsync("/api/v1/runs/" + run + "/" + list + "?maxResults=1000", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("objects");
                foreach (string row in rows.EnumerateArray().Select(r => r.GetRawText()).Order(StringComparer.Ordinal)) ret.Append(list).Append(' ').Append(row).Append('\n');
            }
            return ret.ToString();
        }

        private static async Task<long> ReferencesAsync(ServerHost host, string run, CancellationToken ct)
        {
            List<PayloadReference> all = new List<PayloadReference>();
            PayloadReferenceFilter filter = new PayloadReferenceFilter { MaxResults = 1000 };
            do
            {
                EnumerationResult<PayloadReference> page = await host.Server.Services.Database.PayloadReferences.EnumerateAsync(TenantScope.All, filter, true, ct).ConfigureAwait(false);
                all.AddRange(page.Objects);
                filter.ContinuationToken = page.ContinuationToken;
            }
            while (filter.ContinuationToken != null);
            return all.Count(r => r.RunId == run);
        }

        private static async Task UntilRowsAsync(ServerHost host, string run, string expected, CancellationToken ct)
        {
            string counts = "";
            for (int i = 0; i < 2400 && counts != expected; i++)
            {
                counts = await TraceApiTests.CountsAsync(host, run, ct).ConfigureAwait(false);
                if (counts != expected) await Task.Delay(20, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal(expected, counts, "rows");
        }

        internal static async Task<long> SendAsync(RawRunner link, RunnerRunOffer offer, long sequence, IEnumerable<RunnerRecord> records, CancellationToken ct)
        {
            foreach (RunnerRecord[] part in records.Chunk(20)) CoreAssert.True((await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.Batch(offer, sequence++, part), ct).ConfigureAwait(false)).Accepted, "accepted");
            return sequence;
        }

        private static async Task<RunnerRecord> ReportAsync(bool content, int attempt)
        {
            byte[] report = Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(await TracingExecutor.ReportAsync(content).ConfigureAwait(false)));
            return await RunnerLinkApiTests.ReportAsync(() => Task.FromResult(report), attempt).ConfigureAwait(false);
        }

        private static RunnerActiveRun Held(RunnerRunOffer offer, long last)
        {
            return new RunnerActiveRun { RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, State = RunnerRunStateEnum.Running, LastSequence = last };
        }

        internal static async Task<RawRunner> ConnectAsync(ServerHost host, RunnerCredential made, CancellationToken ct, params RunnerActiveRun[] held)
        {
            RawRunner ret = await RawRunner.ConnectAsync(host, made, ct, held).ConfigureAwait(false);
            await ret.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
            return ret;
        }

        private static string All()
        {
            return TraceApiTests.Expected(4, 20, 22);
        }

        private static string None()
        {
            return String.Join(", ", _Lists.Select(l => l + " " + (l == "cases" ? "2" : "0")));
        }

        private static async Task LiveAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false);
            foreach (bool content in new bool[] { true, false })
            {
                Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct, new { trials = 1, variants = 1, captureContent = content }).ConfigureAwait(false);
                RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
                await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.State(offer, 1, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
                List<RunnerRecord> records = await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false);
                // Half of them first: the rest comes only after rows of the first half were seen.
                long next = await SendAsync(link, offer, 2, records.Take(records.Count / 2), ct).ConfigureAwait(false);
                long seen = 0;
                for (int i = 0; i < 2400 && seen < 1; i++)
                {
                    await Task.Delay(20, ct).ConfigureAwait(false);
                    seen = (await host.Viewer.GetAsync("/api/v1/runs/" + run.Id + "/attempts?maxResults=1", ct).ConfigureAwait(false)).Expect(200).Json.GetProperty("totalRecords").GetInt64();
                }
                CoreAssert.True(seen > 0 && seen < 22, "attempts after half of the records: " + seen);
                next = await SendAsync(link, offer, next, records.Skip(records.Count / 2), ct).ConfigureAwait(false);
                await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
                CoreAssert.Equal(RunStateEnum.Running, (await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false)).State, "the run is not over");
                string live = await RowsAsync(host, run.Id, ct).ConfigureAwait(false);
                CoreAssert.Equal(content, live.Contains(TracingExecutor.Note, StringComparison.Ordinal) && live.Contains("PayloadId\":\"", StringComparison.Ordinal), "content");
                CoreAssert.Equal(content, await ReferencesAsync(host, run.Id, ct).ConfigureAwait(false) > 0, "references");

                next = await SendAsync(link, offer, next, new RunnerRecord[] { await ReportAsync(content, 1).ConfigureAwait(false) }, ct).ConfigureAwait(false);
                await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.End(offer, next), ct).ConfigureAwait(false);
                Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
                CoreAssert.True(done.TelemetryComplete && done.DroppedRecords == 0, "nothing was lost");
                CoreAssert.Equal(All(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows at the end");
            }
        }

        private static async Task RestartAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerRunOffer offer;
            Run run;
            long next;
            List<RunnerRecord> records = await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false);
            using (RawRunner link = await RawRunner.OpenAsync(host, made.RunnerId, made.Secret, ct).ConfigureAwait(false))
            {
                // Three hours behind, so that times without the stored difference would be far off.
                RunnerHandshake hello = RawRunner.Handshake(made.RunnerId);
                hello.SentUtc = DateTime.UtcNow.AddHours(-3);
                await link.SendAsync(hello, ct).ConfigureAwait(false);
                await link.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false);
                run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
                await Task.Delay(300, ct).ConfigureAwait(false);
                foreach (RunnerRecord record in records) Move(record, DateTime.UtcNow.AddHours(-3).AddMilliseconds(-100));
                next = await SendAsync(link, offer, 1, records, ct).ConfigureAwait(false);
                await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            }
            await TraceApiTests.CasesEndedAsync(host, run.Id, ct).ConfigureAwait(false);
            string before = await RowsAsync(host, run.Id, ct).ConfigureAwait(false);
            long references = await ReferencesAsync(host, run.Id, ct).ConfigureAwait(false);
            await host.RestartAsync(ct).ConfigureAwait(false);
            // Without its runner, the server has only what it stored. It reads all of it again.
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.WaitingForRunner, ct).ConfigureAwait(false);
            CoreAssert.Equal(before, await RowsAsync(host, run.Id, ct).ConfigureAwait(false), "rows after the restart");
            using RawRunner back = await ConnectAsync(host, made, ct, Held(offer, next - 1)).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Running, ct).ConfigureAwait(false);
            next = await SendAsync(back, offer, next, new RunnerRecord[] { await ReportAsync(true, 1).ConfigureAwait(false) }, ct).ConfigureAwait(false);
            string turns = Turns(before);
            CoreAssert.True(turns.Length > 0, "there are turns");
            for (int i = 0; i < 10; i++)
            {
                CoreAssert.Equal(turns, Turns(await RowsAsync(host, run.Id, ct).ConfigureAwait(false)), "turns while the trace is read again");
                await Task.Delay(20, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal(references, await ReferencesAsync(host, run.Id, ct).ConfigureAwait(false), "references to content");
            await RunnerLinkApiTests.DeliverAsync(back, RunnerLinkApiTests.End(offer, next), ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(done.TelemetryComplete && done.DroppedRecords == 0, "nothing was lost");
            CoreAssert.Equal(All(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows at the end");
            CoreAssert.Equal(turns, Turns(await RowsAsync(host, run.Id, ct).ConfigureAwait(false)), "turns after the trace was read again");
        }

        private static async Task AgainAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerRunOffer offer;
            Run run;
            long next;
            using (RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
                next = await SendAsync(link, offer, 1, await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false), ct).ConfigureAwait(false);
                await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
                await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.State(offer, next++, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
                await UntilRowsAsync(host, run.Id, None(), ct).ConfigureAwait(false);
                List<RunnerRecord> records = await RunnerLinkApiTests.TraceRecordsAsync(2).ConfigureAwait(false);
                records.Insert(10, new RunnerRecord { Attempt = 2, Sequence = 901, Kind = "telemetry", Data = JsonSerializer.SerializeToElement(new { kind = "Phase", id = "", phase = "Load", status = "Ok" }) });
                next = await SendAsync(link, offer, next, records, ct).ConfigureAwait(false);
                await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            }
            // With the link gone, the run waits, and everything that came is stored. A changed row shows whether it is written again.
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.WaitingForRunner, ct).ConfigureAwait(false);
            Waffle.Server.Core.Database.IDatabase database = host.Server.Services.Database;
            List<Turn> stored = (await database.Turns.EnumerateAsync(Waffle.Server.Core.Database.TenantScope.All, new TurnFilter { ParentId = run.Id, MaxResults = 1000 }, true, ct).ConfigureAwait(false)).Objects;
            CoreAssert.True(stored.Count > 0, "there are turns");
            foreach (Turn turn in stored)
            {
                turn.OutputChars = 4242;
                await database.Turns.UpdateAsync(turn, ct).ConfigureAwait(false);
            }
            string before = Turns(await RowsAsync(host, run.Id, ct).ConfigureAwait(false));
            await host.RestartAsync(ct).ConfigureAwait(false);
            using RawRunner back = await ConnectAsync(host, made, ct, Held(offer, next - 1)).ConfigureAwait(false);
            next = await SendAsync(back, offer, next, new RunnerRecord[] { await ReportAsync(true, 2).ConfigureAwait(false) }, ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(back, RunnerLinkApiTests.End(offer, next, 2), ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(before, Turns(await RowsAsync(host, run.Id, ct).ConfigureAwait(false)), "turns");
            CoreAssert.Equal(All(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows at the end");
            CoreAssert.True(!done.TelemetryComplete && done.DroppedRecords == 1, "a record that was refused before the restart still counts: " + done.DroppedRecords);
        }

        private static string Turns(string rows)
        {
            return String.Join("\n", rows.Split('\n').Where(r => r.StartsWith("turns ", StringComparison.Ordinal)));
        }

        private static void Move(RunnerRecord record, DateTime start)
        {
            Dictionary<string, JsonElement> fields = record.Data!.Value.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
            fields["startUtc"] = JsonSerializer.SerializeToElement(start);
            record.Data = JsonSerializer.SerializeToElement(fields);
        }

        private static async Task PauseAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false);
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
            List<RunnerRecord> records = await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false);
            long next = await SendAsync(link, offer, 1, records.Take(60), ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
            await link.ReceiveAsync<RunnerRunPause>(ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.State(offer, next++, RunnerRunStateEnum.Paused), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            string paused = await RowsAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(paused.Contains("attempts {", StringComparison.Ordinal), "a paused run shows what it did");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            await link.ReceiveAsync<RunnerRunResume>(ct).ConfigureAwait(false);
            next = await SendAsync(link, offer, next, records.Skip(60), ct).ConfigureAwait(false);
            await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            next = await SendAsync(link, offer, next, new RunnerRecord[] { await ReportAsync(true, 1).ConfigureAwait(false) }, ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.End(offer, next), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(All(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows at the end");
        }

        private static async Task GivenUpAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false);
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.State(offer, 1, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
            long next = await SendAsync(link, offer, 2, await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false), ct).ConfigureAwait(false);
            await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.State(offer, next++, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
            await UntilRowsAsync(host, run.Id, None(), ct).ConfigureAwait(false);
            CoreAssert.Equal(0L, await ReferencesAsync(host, run.Id, ct).ConfigureAwait(false), "references of the attempt that was given up");
            next = await SendAsync(link, offer, next, await RunnerLinkApiTests.TraceRecordsAsync(2).ConfigureAwait(false), ct).ConfigureAwait(false);
            await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            next = await SendAsync(link, offer, next, new RunnerRecord[] { await ReportAsync(true, 2).ConfigureAwait(false) }, ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.End(offer, next, 2), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(All(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows at the end");
        }

        private static async Task LostAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            Run run;
            RunnerRunOffer offer;
            using (RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
                await SendAsync(link, offer, 1, await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false), ct).ConfigureAwait(false);
                await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            }
            using RawRunner empty = await ConnectAsync(host, made, ct).ConfigureAwait(false);
            RunnerRunOffer second = await RunnerLinkApiTests.TakeAsync(empty, ct).ConfigureAwait(false);
            CoreAssert.True(second.RunId == run.Id && second.LeaseEpoch > offer.LeaseEpoch, "a new lease");
            CoreAssert.Equal(None(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows before the new start");
            long next = await SendAsync(empty, second, 1, await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false), ct).ConfigureAwait(false);
            await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            next = await SendAsync(empty, second, next, new RunnerRecord[] { await ReportAsync(true, 1).ConfigureAwait(false) }, ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(empty, RunnerLinkApiTests.End(second, next), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.Equal(All(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows at the end");
        }

        private static async Task RefusedAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false);
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
            List<RunnerRecord> records = await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false);
            RunnerRecord nameless = new RunnerRecord { Attempt = 1, Sequence = 901, Kind = "telemetry", Data = JsonSerializer.SerializeToElement(new { kind = "Phase", id = "", phase = "Load", status = "Ok" }) };
            RunnerRecord nonsense = new RunnerRecord { Attempt = 1, Sequence = 902, Kind = "telemetry", Data = JsonSerializer.SerializeToElement(new { kind = "Turn", sequence = "no number" }) };
            records.Insert(10, nameless);
            records.Insert(30, nonsense);
            long next = await SendAsync(link, offer, 1, records, ct).ConfigureAwait(false);
            await UntilRowsAsync(host, run.Id, All(), ct).ConfigureAwait(false);
            next = await SendAsync(link, offer, next, new RunnerRecord[] { await ReportAsync(true, 1).ConfigureAwait(false) }, ct).ConfigureAwait(false);
            await RunnerLinkApiTests.DeliverAsync(link, RunnerLinkApiTests.End(offer, next), ct).ConfigureAwait(false);
            Run done = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false);
            CoreAssert.True(!done.TelemetryComplete && done.DroppedRecords == 2, "both are counted: " + done.DroppedRecords);
        }

        private static async Task CancelledAsync(ServerHost host, bool waiting, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            Run run;
            RunnerRunOffer offer;
            long next;
            List<RunnerRecord> records = await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false);
            // Without the end of the second phase, as when the work is cut off.
            using (RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
                next = await SendAsync(link, offer, 1, records.Take(60), ct).ConfigureAwait(false);
            }
            if (waiting) await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.WaitingForRunner, ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            Run cancelled = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
            string rows = await RowsAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(!cancelled.TelemetryComplete && rows.Contains("attempts {", StringComparison.Ordinal), "the trace is there and said to have gaps");
            CoreAssert.True(!rows.Contains("\"status\":\"running\"", StringComparison.Ordinal), "no phase runs on");
            CoreAssert.True(await ExecutorApiTests.JournalAsync(host, run.Id, ct).ConfigureAwait(false) > 0, "the delivery is kept until the runner was told");
            using RawRunner back = await RawRunner.ConnectAsync(host, made, ct, Held(offer, next)).ConfigureAwait(false);
            CoreAssert.Equal(RunnerInstructionEnum.Cancel, (await back.ReceiveAsync<RunnerHandshakeAck>(ct).ConfigureAwait(false)).Runs.Single().Action, "the returning runner is told");
            CoreAssert.True((await RunnerLinkApiTests.DeliverAsync(back, RunnerLinkApiTests.End(offer, next, outcome: RunnerRunOutcomeEnum.Cancelled), ct).ConfigureAwait(false)).Accepted, "its end is taken");
            CoreAssert.Equal(0L, await ExecutorApiTests.JournalAsync(host, run.Id, ct).ConfigureAwait(false), "nothing is left of the delivery");
        }

        private static async Task RevokedAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false);
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
            await SendAsync(link, offer, 1, await RunnerLinkApiTests.TraceRecordsAsync(1).ConfigureAwait(false), ct).ConfigureAwait(false);
            (await host.Admin.PostAsync("/api/v1/runners/" + made.RunnerId + "/revoke", null, ct).ConfigureAwait(false)).Expect(200);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
            CoreAssert.Equal(All(), await TraceApiTests.CountsAsync(host, run.Id, ct).ConfigureAwait(false), "rows");
        }

        private static async Task OutageAsync(ServerHost host, CancellationToken ct)
        {
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            Run run;
            RunnerRunOffer offer;
            long next;
            using (RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false))
            {
                run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
                next = await SendAsync(link, offer, 1, new RunnerRecord[] { await ReportAsync(true, 1).ConfigureAwait(false) }, ct).ConfigureAwait(false);
                FaultyDatabase.Away = true;
            }
            int refused = FaultyDatabase.Refused;
            try
            {
                // The runner is away, so the server looks it up again and again.
                await ExecutorApiTests.UntilAsync(() => FaultyDatabase.Refused > refused, "the database was asked", ct).ConfigureAwait(false);
            }
            finally
            {
                FaultyDatabase.Away = false;
            }
            using RawRunner back = await ConnectAsync(host, made, ct, Held(offer, next - 1)).ConfigureAwait(false);
            CoreAssert.True((await RunnerLinkApiTests.DeliverAsync(back, RunnerLinkApiTests.End(offer, next), ct).ConfigureAwait(false)).Accepted, "the lease is still there");
            CoreAssert.True((await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Completed, ct).ConfigureAwait(false)).Complete, "complete");
        }

        private static async Task ContentAsync(ServerHost host, CancellationToken ct)
        {
            const string quote = "a quoted secret reply";
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            using RawRunner link = await ConnectAsync(host, made, ct).ConfigureAwait(false);
            foreach (bool content in new bool[] { true, false })
            {
                Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct, new { trials = 1, variants = 1, captureContent = content }).ConfigureAwait(false);
                RunnerRunOffer offer = await RunnerLinkApiTests.TakeAsync(link, ct).ConfigureAwait(false);
                EvaluationReport report = await TracingExecutor.ReportAsync(false).ConfigureAwait(false);
                ReportMessage message = new ReportMessage { Code = "x", Text = "It stopped: " + quote };
                message.Parameters["error"] = quote;
                report.Messages = new List<ReportMessage> { message };
                report.Warnings.Add(message.Text);
                report.IncompleteReason = message.Text;
                byte[] json = Encoding.UTF8.GetBytes(JsonReportWriter.Serialize(report));
                long next = await SendAsync(link, offer, 1, new RunnerRecord[] { await RunnerLinkApiTests.ReportAsync(() => Task.FromResult(json), 1).ConfigureAwait(false) }, ct).ConfigureAwait(false);
                RunnerRunStateMessage state = RunnerLinkApiTests.State(offer, next++, RunnerRunStateEnum.Running);
                state.Message = quote;
                state.Continues = true;
                await RunnerLinkApiTests.DeliverAsync(link, state, ct).ConfigureAwait(false);
                RunnerRunCompleted end = RunnerLinkApiTests.End(offer, next, outcome: RunnerRunOutcomeEnum.Failed);
                end.Code = "subjectFailed";
                end.Reason = quote;
                await RunnerLinkApiTests.DeliverAsync(link, end, ct).ConfigureAwait(false);
                Run failed = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Failed, ct).ConfigureAwait(false);
                CoreAssert.Equal("subjectFailed", failed.ErrorCode, "code");
                foreach (string path in new string[] { "", "/report", "/events?maxResults=1000" })
                    CoreAssert.Equal(content, (await host.Admin.GetAsync("/api/v1/runs/" + run.Id + path, ct).ConfigureAwait(false)).Expect(200).Text.Contains(quote, StringComparison.Ordinal), "quote in " + path + " with content " + content);
            }
        }
    }
}

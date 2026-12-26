namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Runner;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Link;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// RunnerAgent against a server on real WebSockets: leases, delivery, restarts, cancel, pause and policy.
    /// </summary>
    public static class RunnerAgentTests
    {
        private const string _Suite = "RunnerAgent";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Runner agent", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "RunIsDelivered", "An accepted run delivers states, records and its end, and is then deleted", RunIsDeliveredAsync),
                new TestCaseDescriptor(_Suite, "ServerRestart", "The server stops during a run: the run goes on and everything arrives once", ServerRestartAsync),
                new TestCaseDescriptor(_Suite, "LostAcknowledgements", "Messages whose acknowledgement was lost are sent again unchanged and stored once", LostAcknowledgementsAsync),
                new TestCaseDescriptor(_Suite, "ResendWithoutReconnect", "Messages are sent again when no acknowledgement comes on an open link", ResendAsync),
                new TestCaseDescriptor(_Suite, "KilledAndRestarted", "A killed runner starts the run again as attempt 2 with the same seed", KilledAsync),
                new TestCaseDescriptor(_Suite, "KilledAfterEnd", "A runner killed after a run ended delivers it without running it again", KilledAfterEndAsync),
                new TestCaseDescriptor(_Suite, "CleanStop", "A clean stop interrupts the run without ending it, and it continues later", CleanStopAsync),
                new TestCaseDescriptor(_Suite, "TooManyRestarts", "A run that keeps being interrupted fails after the allowed attempts", TooManyRestartsAsync),
                new TestCaseDescriptor(_Suite, "DuplicateOffer", "The same offer twice starts one run and gets the same answer", DuplicateOfferAsync),
                new TestCaseDescriptor(_Suite, "FinishedOffer", "An offer that was delivered is refused, also after a restart", FinishedOfferAsync),
                new TestCaseDescriptor(_Suite, "HigherEpoch", "A higher epoch replaces the lease, and a lower one is refused", HigherEpochAsync),
                new TestCaseDescriptor(_Suite, "Capacity", "Offers beyond the limit are refused as retryable, and capacity returns", CapacityAsync),
                new TestCaseDescriptor(_Suite, "RejectedLease", "A rejected lease stops the run and deletes it", RejectedLeaseAsync),
                new TestCaseDescriptor(_Suite, "DiscardAtHandshake", "Discard in the handshake answer drops the run", DiscardAsync),
                new TestCaseDescriptor(_Suite, "CancelRunning", "Cancel stops a running run", CancelRunningAsync),
                new TestCaseDescriptor(_Suite, "CancelAtOnce", "Cancel right after the offer ends the run", CancelAtOnceAsync),
                new TestCaseDescriptor(_Suite, "CancelPaused", "Cancel ends a paused run", CancelPausedAsync),
                new TestCaseDescriptor(_Suite, "CancelWhileAway", "A cancel given while the runner was away arrives with the handshake", CancelWhileAwayAsync),
                new TestCaseDescriptor(_Suite, "CancelAfterEnd", "Cancel after the end changes nothing", CancelAfterEndAsync),
                new TestCaseDescriptor(_Suite, "CancelUnknown", "Cancel, pause and resume of an unknown run or lease get unknownRun", CancelUnknownAsync),
                new TestCaseDescriptor(_Suite, "CancelRace", "Cancel at random moments always gives exactly one end", CancelRaceAsync),
                new TestCaseDescriptor(_Suite, "PauseResume", "Pause and resume report their states, can be repeated and survive a restart", PauseResumeAsync),
                new TestCaseDescriptor(_Suite, "Revoked", "A revoked credential cancels the runs and ends the runner", RevokedAsync),
                new TestCaseDescriptor(_Suite, "RevokedAway", "A runner that was revoked while it was away ends when it returns", RevokedAwayAsync),
                new TestCaseDescriptor(_Suite, "NotRevoked", "A credential that is only refused does not end the runner", NotRevokedAsync),
                new TestCaseDescriptor(_Suite, "RevokedStore", "Only the revoked credential is deleted", RevokedStoreAsync),
                new TestCaseDescriptor(_Suite, "TimeLimit", "The local time limit ends a run as incomplete", TimeLimitAsync),
                new TestCaseDescriptor(_Suite, "ExecutorFails", "An unexpected failure ends the run and the runner goes on", ExecutorFailsAsync),
                new TestCaseDescriptor(_Suite, "PolicyDenials", "Work outside the policy is refused with a code, a reason and a remedy", PolicyDenialsAsync),
                new TestCaseDescriptor(_Suite, "ServerCannotWiden", "Nothing in an offer widens the local limits, programs or arguments", ServerCannotWidenAsync),
                new TestCaseDescriptor(_Suite, "PolicyChange", "A changed policy is advertised again and applies at once", PolicyChangeAsync),
                new TestCaseDescriptor(_Suite, "PolicyUnreadable", "With a damaged policy file nothing is allowed", PolicyUnreadableAsync),
                new TestCaseDescriptor(_Suite, "ClockDifference", "A server clock hours away is reported and changes nothing", ClockDifferenceAsync),
                new TestCaseDescriptor(_Suite, "Secrets", "Keys appear in no message, spool, file or log", SecretsAsync),
                new TestCaseDescriptor(_Suite, "WaitingForSecret", "After a restart a run with a literal key waits for the offer again", WaitingForSecretAsync),
                new TestCaseDescriptor(_Suite, "SpoolLimit", "When the spool is full, records are dropped, counted and the end still arrives", SpoolLimitAsync),
                new TestCaseDescriptor(_Suite, "LargeRecords", "Records above the message limit arrive whole", LargeRecordsAsync),
                new TestCaseDescriptor(_Suite, "Requests", "Subject tests, model lists and pack checks are answered with their correlation id", RequestsAsync),
                new TestCaseDescriptor(_Suite, "RequestLimits", "More than four tests are refused as busy, and slow ones time out", RequestLimitsAsync),
                new TestCaseDescriptor(_Suite, "OtherEnrollment", "Runs of another enrollment are left alone", OtherEnrollmentAsync),
                new TestCaseDescriptor(_Suite, "OneProcess", "A second runner on the same folder does not start", OneProcessAsync),
                new TestCaseDescriptor(_Suite, "NotEnrolled", "Without a credential the runner says how to enroll", NotEnrolledAsync),
                new TestCaseDescriptor(_Suite, "ManyRuns", "Several runs at a time over an unstable link all arrive once", ManyRunsAsync),
                new TestCaseDescriptor(_Suite, "Status", "The status file shows the link and the runs", StatusAsync)
            });
        }

        private static Func<RunnerRunContext, CancellationToken, Task<RunnerRunResult>> Writes(int records, int delayMs = 1)
        {
            return async (context, token) =>
            {
                for (int i = 0; i < records; i++)
                {
                    context.Records!.Write("trial", "{\"n\":" + i + "}", null);
                    if (delayMs > 0) await Task.Delay(delayMs, token).ConfigureAwait(false);
                }
                return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed };
            };
        }

        private static void Numbers(RunnerFixture f, string runId, int count, int attempt = 1)
        {
            List<int> got = f.Server.Records(runId).Where(r => r.Attempt == attempt && r.Kind == "trial").Select(r => r.Data!.Value.GetProperty("n").GetInt32()).ToList();
            CoreAssert.Equal(String.Join(",", Enumerable.Range(0, count)), String.Join(",", got), "records of " + runId);
            CoreAssert.Equal(String.Join(",", Enumerable.Range(1, count)), String.Join(",", f.Server.Records(runId).Where(r => r.Attempt == attempt && r.Kind == "trial").Select(r => r.Sequence)), "record sequences of " + runId);
        }

        private static bool Gone(RunnerFixture f)
        {
            string runs = Path.Combine(f.Folder, "runs");
            return !Directory.Exists(runs) || !Directory.EnumerateDirectories(runs).Any();
        }

        private static string States(RunnerFixture f, string runId)
        {
            return String.Join(",", f.Server.Stored(runId).OfType<RunnerRunStateMessage>().Select(s => s.State.ToString()));
        }

        private static async Task RunIsDeliveredAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = Writes(25);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                RunnerRunAccepted accepted = await f.ReceivedAsync<RunnerRunAccepted>().ConfigureAwait(false);
                CoreAssert.Equal("c-r1", accepted.CorrelationId, "correlation id");
                CoreAssert.Equal(7, accepted.Seed, "seed of the offer");
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, end.Outcome, "outcome");
                CoreAssert.Equal(25L, end.Records, "record count");
                CoreAssert.True(end.TelemetryComplete, "telemetry complete");
                CoreAssert.True(!end.HasReport, "no report was made");
                CoreAssert.Equal("Running", States(f, "r1"), "states");
                Numbers(f, "r1", 25);
                await RunnerFixture.UntilAsync(() => Gone(f), "the delivered run is deleted").ConfigureAwait(false);
                f.NoViolations();
            }
        }

        private static async Task ServerRestartAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            using (SemaphoreSlim half = new SemaphoreSlim(0))
            {
                f.Executor!.Work = async (context, token) =>
                {
                    for (int i = 0; i < 200; i++)
                    {
                        context.Records!.Write("trial", "{\"n\":" + i + "}", null);
                        if (i == 60) await half.WaitAsync(token).ConfigureAwait(false);
                        await Task.Delay(1, token).ConfigureAwait(false);
                    }
                    return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed };
                };
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count > 5, "some records arrive").ConfigureAwait(false);
                f.Server.Stop();
                int before = f.Server.Records("r1").Count;
                half.Release();
                // The run ends while the server is away.
                await RunnerFixture.UntilAsync(() => f.Agent!.GetStatus().Runs.Exists(r => r.Finished), "the run ends without a server").ConfigureAwait(false);
                CoreAssert.True(f.Server.End("r1") == null && before < 200, "the end was not delivered yet");
                f.Server.Start();
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                Numbers(f, "r1", 200);
                CoreAssert.Equal(200L, end.Records, "record count");
                CoreAssert.Equal(1, f.Executor.Runs.Count, "the run was executed once");
                await RunnerFixture.UntilAsync(() => Gone(f), "the delivered run is deleted").ConfigureAwait(false);
                f.NoViolations();
            }
        }

        private static async Task LostAcknowledgementsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                // Waits for the server after every tenth record, so that there are at least ten batches however busy the machine is.
                f.Executor!.Work = async (context, token) =>
                {
                    for (int i = 0; i < 100; i++)
                    {
                        context.Records!.Write("trial", "{\"n\":" + i + "}", null);
                        if (i % 10 == 9) await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count > i, "record " + i + " arrives").WaitAsync(token).ConfigureAwait(false);
                    }
                    return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed };
                };
                f.Server.EditAck = (handshake, ack) =>
                {
                    // Like a server whose last writes are unknown to it: the runner starts again from what it knows.
                    foreach (RunnerRunInstruction i in ack.Runs) i.LastSequence = 0;
                };
                int cut = 0;
                f.Server.Received = (link, message) =>
                {
                    // The message was stored; the connection dies with its acknowledgement on the way.
                    if (message is RunnerTelemetryBatch && cut++ % 3 == 1) link.Drop();
                    return Task.CompletedTask;
                };
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                Numbers(f, "r1", 100);
                CoreAssert.True(f.Server.Links.Count > 2, "the link was cut several times");
                f.NoViolations();
            }
        }

        private static async Task ResendAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Timings.AcknowledgementTimeout = TimeSpan.FromMilliseconds(200);
                f.Executor!.Work = Writes(5);
                f.Server.Acknowledge = false;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerRunCompleted>().Count() > 1, "the end is sent twice").ConfigureAwait(false);
                f.Server.Acknowledge = true;
                await f.EndAsync("r1").ConfigureAwait(false);
                Numbers(f, "r1", 5);
                CoreAssert.Equal(1, f.Server.Links.Count, "one link was enough");
                List<string> sent = f.Server.Raw.Where(r => r.Contains("runCompleted", StringComparison.Ordinal)).Distinct().ToList();
                CoreAssert.Equal(1, sent.Count, "different texts of the same message");
            }
        }

        private static async Task KilledAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = async (context, token) =>
                {
                    context.Records!.Write("trial", "{\"n\":0}", null);
                    if (context.Attempt == 1) await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                    return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed };
                };
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.Settings.Seed = null;
                await f.SendAsync(offer).ConfigureAwait(false);
                int seed = (await f.ReceivedAsync<RunnerRunAccepted>().ConfigureAwait(false)).Seed;
                await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count > 0, "a record of the first attempt").ConfigureAwait(false);
                f.Server.Stop();
                await f.CrashAsync().ConfigureAwait(false);
                f.Server.Start();
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(2, end.Attempt, "attempt");
                CoreAssert.Equal(2, f.Executor.Runs.Count, "executions");
                CoreAssert.Equal(seed, f.Executor.Runs[1].Seed, "seed of the second attempt");
                List<RunnerRunStateMessage> states = f.Server.Stored("r1").OfType<RunnerRunStateMessage>().ToList();
                CoreAssert.Equal("1:False,2:False", String.Join(",", states.Select(s => s.Attempt + ":" + s.Continues)), "attempts start over without the resume capability");
                CoreAssert.Equal(1, f.Server.Records("r1").Count(r => r.Attempt == 2), "records of the second attempt");
                f.NoViolations();
            }
        }

        private static async Task KilledAfterEndAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = Writes(10);
                f.Server.Acknowledge = false;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunCompleted>().ConfigureAwait(false);
                await f.CrashAsync().ConfigureAwait(false);
                f.Server.Acknowledge = true;
                await f.StartAsync().ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                Numbers(f, "r1", 10);
                CoreAssert.Equal(1, f.Executor.Runs.Count, "executions");
                f.NoViolations();
            }
        }

        private static async Task CleanStopAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = (context, token) => context.Attempt == 1 ? ScriptedRunnerExecutor.WaitAsync(context, token) : Writes(3)(context, token);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 1, "the run starts").ConfigureAwait(false);
                await f.StopAsync().ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Link().ClosedByRunner != null, "the runner says goodbye").ConfigureAwait(false);
                CoreAssert.Equal(System.Net.WebSockets.WebSocketCloseStatus.NormalClosure, f.Server.Link().ClosedByRunner!.Value, "close status");
                CoreAssert.True(f.Server.End("r1") == null, "a stop must not end the run");
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.Equal(2, (await f.EndAsync("r1").ConfigureAwait(false)).Attempt, "attempt");
                f.NoViolations();
            }
        }

        private static async Task TooManyRestartsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p => p.MaxAttempts = 2);
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                for (int i = 1; i <= 2; i++)
                {
                    int expected = i;
                    await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == expected, "attempt " + i).ConfigureAwait(false);
                    await f.StopAsync().ConfigureAwait(false);
                    await f.StartAsync().ConfigureAwait(false);
                }
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.TooManyRestarts, end.Code, "code");
                CoreAssert.Equal(RunnerRunOutcomeEnum.Failed, end.Outcome, "outcome");
                CoreAssert.Equal(2, f.Executor.Runs.Count, "executions");
            }
        }

        private static async Task DuplicateOfferAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = Writes(10, 5);
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.Settings.Seed = null;
                for (int i = 0; i < 5; i++) await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerRunAccepted>().Count() == 5, "five answers").ConfigureAwait(false);
                CoreAssert.Equal(1, f.Server.Messages.OfType<RunnerRunAccepted>().Select(a => a.Seed).Distinct().Count(), "different seeds");
                await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(1, f.Executor.Runs.Count, "executions");
                Numbers(f, "r1", 10);
            }
        }

        private static async Task FinishedOfferAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => Gone(f), "the run is deleted").ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.AlreadyFinished, (await f.ReceivedAsync<RunnerRunRefused>().ConfigureAwait(false)).Code, "code");
                await f.StopAsync().ConfigureAwait(false);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerRunRefused>().Count() == 2, "refused after a restart").ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1", 2)).ConfigureAwait(false);
                await f.EndAsync("r1", 2).ConfigureAwait(false);
                CoreAssert.Equal(2, f.Executor!.Runs.Count, "executions");
            }
        }

        private static async Task HigherEpochAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = (context, token) => context.Offer.LeaseEpoch == 1 ? ScriptedRunnerExecutor.WaitAsync(context, token) : Writes(4)(context, token);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 1, "the first lease runs").ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1", 3)).ConfigureAwait(false);
                await f.EndAsync("r1", 3).ConfigureAwait(false);
                CoreAssert.True(f.Server.End("r1", 1) == null, "the old lease must not end");
                CoreAssert.Equal(1L, f.Server.Stored("r1", 3)[0].Sequence, "a new lease starts at 1");
                await f.SendAsync(RunnerFixture.Offer("r1", 2)).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.StaleLease, (await f.ReceivedAsync<RunnerRunRefused>().ConfigureAwait(false)).Code, "code of a lower epoch");
                f.NoViolations();
            }
        }

        private static async Task CapacityAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            using (SemaphoreSlim gate = new SemaphoreSlim(0))
            {
                f.Policy(p => p.MaxRuns = 2);
                f.Executor!.Work = async (context, token) =>
                {
                    await gate.WaitAsync(token).ConfigureAwait(false);
                    return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed };
                };
                await f.StartAsync().ConfigureAwait(false);
                foreach (string id in new string[] { "a", "b", "c" }) await f.SendAsync(RunnerFixture.Offer(id)).ConfigureAwait(false);
                RunnerRunRefused refused = await f.ReceivedAsync<RunnerRunRefused>().ConfigureAwait(false);
                CoreAssert.Equal("c atCapacity True", refused.RunId + " " + refused.Code + " " + refused.Retryable, "refusal");
                await f.ReceivedAsync<RunnerHeartbeat>(h => h.FreeRuns == 0 && h.ActiveRuns.Count == 2).ConfigureAwait(false);
                gate.Release();
                await RunnerFixture.UntilAsync(() => f.Server.End("a") != null || f.Server.End("b") != null, "one ends").ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("c")).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunAccepted>(a => a.RunId == "c").ConfigureAwait(false);
                gate.Release(2);
                foreach (string id in new string[] { "a", "b", "c" }) await f.EndAsync(id).ConfigureAwait(false);
            }
        }

        private static async Task RejectedLeaseAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                bool stopped = false;
                f.Executor!.Work = async (context, token) =>
                {
                    try
                    {
                        return await Writes(100000)(context, token).ConfigureAwait(false);
                    }
                    finally
                    {
                        stopped = true;
                    }
                };
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count > 0, "records arrive").ConfigureAwait(false);
                f.Server.Stale.Add("r1:1");
                await RunnerFixture.UntilAsync(() => stopped && Gone(f), "the run is dropped").ConfigureAwait(false);
                CoreAssert.True(f.Server.End("r1") == null, "a lost lease must not report an end");
                await f.ReceivedAsync<RunnerHeartbeat>(h => h.ActiveRuns.Count == 0 && h.FreeRuns == 1 && f.Server.Messages.IndexOf(h) > 5).ConfigureAwait(false);
            }
        }

        private static async Task DiscardAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 1, "the run starts").ConfigureAwait(false);
                f.Server.Stale.Add("r1:1");
                f.Server.Link().Drop();
                await RunnerFixture.UntilAsync(() => Gone(f), "the run is dropped").ConfigureAwait(false);
            }
        }

        private static async Task CancelRunningAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = Writes(100000);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Records("r1").Count > 3, "records arrive").ConfigureAwait(false);
                await f.SendAsync(new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Cancelled, end.Outcome, "outcome");
                CoreAssert.Equal("Running,Cancelling", States(f, "r1"), "states");
                Numbers(f, "r1", (int)end.Records);
                f.NoViolations();
            }
        }

        private static async Task CancelAtOnceAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Cancelled, (await f.EndAsync("r1").ConfigureAwait(false)).Outcome, "outcome");
                f.NoViolations();
            }
        }

        private static async Task CancelPausedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>().ConfigureAwait(false);
                await f.SendAsync(new RunnerRunPause { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>(s => s.State == RunnerRunStateEnum.Paused).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunResume { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Cancelled, (await f.EndAsync("r1").ConfigureAwait(false)).Outcome, "outcome");
                CoreAssert.Equal("Running,Pausing,Paused,Cancelling", States(f, "r1"), "states");
            }
        }

        private static async Task CancelWhileAwayAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>().ConfigureAwait(false);
                f.Server.EditAck = (handshake, ack) =>
                {
                    foreach (RunnerRunInstruction i in ack.Runs) i.Action = RunnerInstructionEnum.Cancel;
                };
                f.Server.Link().Drop();
                CoreAssert.Equal(RunnerRunOutcomeEnum.Cancelled, (await f.EndAsync("r1").ConfigureAwait(false)).Outcome, "outcome");
            }
        }

        private static async Task CancelAfterEndAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Server.Acknowledge = false;
                f.Timings.AcknowledgementTimeout = TimeSpan.FromMilliseconds(300);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunCompleted>().ConfigureAwait(false);
                await f.SendAsync(new RunnerRunCancel { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunPause { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                f.Server.Acknowledge = true;
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, (await f.EndAsync("r1").ConfigureAwait(false)).Outcome, "outcome");
                CoreAssert.Equal("Running", States(f, "r1"), "states");
                f.NoViolations();
            }
        }

        private static async Task CancelUnknownAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunCancel { CorrelationId = "x1", RunId = "nope", LeaseEpoch = 1 }).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunPause { CorrelationId = "x2", RunId = "r1", LeaseEpoch = 2 }).ConfigureAwait(false);
                await f.SendAsync(new RunnerRunResume { CorrelationId = "x3", RunId = "nope", LeaseEpoch = 1 }).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerErrorMessage>().Count() == 3, "three errors").ConfigureAwait(false);
                CoreAssert.Equal("x1:unknownRun,x2:unknownRun,x3:unknownRun", String.Join(",", f.Server.Messages.OfType<RunnerErrorMessage>().Select(e => e.CorrelationId + ":" + e.Code)), "errors");
                CoreAssert.True(f.Agent!.GetStatus().Runs.Single().State != RunnerRunStateEnum.Cancelling, "the other lease goes on");
            }
        }

        private static async Task CancelRaceAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p => p.MaxRuns = 64);
                f.Executor!.Work = Writes(6, 2);
                await f.StartAsync().ConfigureAwait(false);
                for (int i = 0; i < 40; i++)
                {
                    await f.SendAsync(RunnerFixture.Offer("r" + i)).ConfigureAwait(false);
                    await Task.Delay(i % 20, ct).ConfigureAwait(false);
                    await f.SendAsync(new RunnerRunCancel { RunId = "r" + i, LeaseEpoch = 1 }).ConfigureAwait(false);
                }
                for (int i = 0; i < 40; i++)
                {
                    RunnerRunCompleted end = await f.EndAsync("r" + i).ConfigureAwait(false);
                    CoreAssert.True(end.Outcome == RunnerRunOutcomeEnum.Completed || end.Outcome == RunnerRunOutcomeEnum.Cancelled, "outcome " + end.Outcome);
                    CoreAssert.Equal(1, f.Server.Stored("r" + i).OfType<RunnerRunCompleted>().Count(), "ends");
                    if (end.Outcome == RunnerRunOutcomeEnum.Completed) CoreAssert.True(!States(f, "r" + i).Contains("Cancelling", StringComparison.Ordinal), "completed after cancelling");
                }
                f.NoViolations();
            }
        }

        private static async Task PauseResumeAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                using (SemaphoreSlim go = new SemaphoreSlim(0))
                {
                    f.Executor!.Work = async (context, token) =>
                    {
                        await go.WaitAsync(token).ConfigureAwait(false);
                        return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed };
                    };
                    await f.StartAsync().ConfigureAwait(false);
                    await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                    await f.ReceivedAsync<RunnerRunStateMessage>().ConfigureAwait(false);
                    for (int i = 0; i < 2; i++) await f.SendAsync(new RunnerRunPause { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                    await f.ReceivedAsync<RunnerRunStateMessage>(s => s.State == RunnerRunStateEnum.Paused).ConfigureAwait(false);
                    CoreAssert.True(f.Executor.Runs[0].Gate.Paused, "the gate is closed");
                    await f.StopAsync().ConfigureAwait(false);
                    await f.StartAsync().ConfigureAwait(false);
                    await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 2 && f.Executor.Runs[1].Gate.Paused, "still paused after a restart").ConfigureAwait(false);
                    for (int i = 0; i < 2; i++) await f.SendAsync(new RunnerRunResume { RunId = "r1", LeaseEpoch = 1 }).ConfigureAwait(false);
                    await RunnerFixture.UntilAsync(() => !f.Executor.Runs[1].Gate.Paused, "resumed").ConfigureAwait(false);
                    go.Release();
                    await f.EndAsync("r1").ConfigureAwait(false);
                    CoreAssert.Equal("Running,Pausing,Paused,Running,Pausing,Paused,Running", States(f, "r1"), "states");
                }
            }
        }

        private static async Task RevokedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                bool stopped = false;
                f.Executor!.Work = async (context, token) =>
                {
                    try { return await ScriptedRunnerExecutor.WaitAsync(context, token).ConfigureAwait(false); }
                    finally { stopped = true; }
                };
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>().ConfigureAwait(false);
                await f.SendAsync(new RunnerCredentialRevoked { Reason = "removed by an admin" }).ConfigureAwait(false);
                await EndsAsync(f).ConfigureAwait(false);
                CoreAssert.True(stopped, "the run stops");
                CoreAssert.True(f.Log.Lines.Exists(l => l.Contains("removed by an admin", StringComparison.Ordinal)), "the reason is logged");
            }
        }

        private static async Task EndsAsync(RunnerFixture f)
        {
            try
            {
                await f.Running.WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
            }
            catch (RunnerProtocolException ex)
            {
                CoreAssert.True(ex.Code == RunnerErrorCodes.CredentialRevoked && ex.Message.Contains("Enroll again", StringComparison.Ordinal), ex.Message);
                RunnerStatus? status = new RunnerStatusStore(f.Folder).Load();
                CoreAssert.True(status != null && status.Code == RunnerErrorCodes.CredentialRevoked && status.Reason != null, "the last status: " + status?.Code);
                CoreAssert.True(new RunnerCredentialStore(f.Folder).Load() == null, "the credential is deleted, so a service does not start the runner again");
                return;
            }
            throw new InvalidOperationException("The runner ended as if nothing had happened.");
        }

        private static async Task RevokedAwayAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Server.EditAck = (_, ack) =>
                {
                    ack.Accepted = false;
                    ack.Code = RunnerErrorCodes.CredentialRevoked;
                    ack.Reason = "The credential was revoked.";
                };
                await f.StartAsync(false).ConfigureAwait(false);
                await EndsAsync(f).ConfigureAwait(false);
            }
        }

        private static async Task NotRevokedAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Server.RefuseWith = 401;
                await f.StartAsync(false).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Agent!.GetStatus().Code == RunnerErrorCodes.CredentialInvalid, "refused").ConfigureAwait(false);
                await Task.Delay(300, ct).ConfigureAwait(false);
                CoreAssert.True(!f.Running.IsCompleted && new RunnerCredentialStore(f.Folder).Load() != null, "a proxy can answer like this too, so the runner tries again");
                f.Server.RefuseWith = null;
                await RunnerFixture.UntilAsync(() => f.Agent!.GetStatus().Link == RunnerLinkStateEnum.Connected, "connected").ConfigureAwait(false);
            }
        }

        private static Task RevokedStoreAsync(CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            using (RunnerFixture f = new RunnerFixture())
            {
                RunnerCredentialStore store = new RunnerCredentialStore(f.Folder);
                RunnerCredential old = store.Load()!;
                f.Enroll(f.Folder, old.RunnerId, "wfr_another_credential");
                store.Remove(old);
                CoreAssert.Equal("wfr_another_credential", store.Load()!.Secret, "a new enrollment stays");
                store.Remove(store.Load()!);
                store.Remove(old);
                CoreAssert.True(store.Load() == null, "deleted, and deleting again is fine");
            }
            return Task.CompletedTask;
        }

        private static async Task TimeLimitAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p => p.MaxRunMinutes = 2);
                f.Timings.MinuteLength = TimeSpan.FromMilliseconds(100);
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal("Incomplete timeLimit", end.Outcome + " " + end.Code, "end");
                CoreAssert.True((end.Reason ?? "").Contains("2 minute", StringComparison.Ordinal), "reason: " + end.Reason);
            }
        }

        private static async Task ExecutorFailsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = (context, token) => context.Offer.RunId == "bad" ? throw new InvalidOperationException("boom") : Writes(1)(context, token);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("bad")).ConfigureAwait(false);
                RunnerRunCompleted end = await f.EndAsync("bad").ConfigureAwait(false);
                CoreAssert.Equal("Failed internalError boom", end.Outcome + " " + end.Code + " " + end.Reason, "end");
                await f.SendAsync(RunnerFixture.Offer("good")).ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, (await f.EndAsync("good").ConfigureAwait(false)).Outcome, "the next run");
            }
        }

        private static async Task PolicyDenialsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p => p.Endpoints = new List<string> { "models.example.com" });
                f.Variables["SECRET_KEY"] = "value-of-secret-key";
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.Equal("api,judge,suites", String.Join(",", f.Server.Messages.OfType<RunnerHandshake>().First().Capabilities.OrderBy(c => c, StringComparer.Ordinal)), "advertised by default");

                RunnerRunOffer endpoint = RunnerFixture.Offer("endpoint");
                RunnerRunOffer harness = RunnerFixture.Offer("harness");
                harness.Subject = new RunnerSubject { Access = RunnerAccessEnum.Harness, Harness = "claude-code", Model = "m" };
                RunnerRunOffer command = RunnerFixture.Offer("command");
                command.Subject = new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "x; rm -rf ~" };
                RunnerRunOffer key = RunnerFixture.Offer("key");
                key.Subject.Endpoint = "https://models.example.com/v1";
                key.Subject.Auth = "bearer";
                key.Subject.ApiKeyRef = "env:SECRET_KEY";
                RunnerRunOffer pack = RunnerFixture.Offer("pack");
                pack.Subject.Endpoint = "https://models.example.com/v1";
                pack.Packs.Add(new RunnerPackRef { Name = "p", Sha256 = new string('a', 64) });
                RunnerRunOffer judge = RunnerFixture.Offer("judge");
                judge.Subject.Endpoint = "https://models.example.com/v1";
                judge.Judge = new RunnerJudge { Subject = RunnerFixture.Offer("x").Subject };
                foreach (RunnerRunOffer offer in new RunnerRunOffer[] { endpoint, harness, command, key, pack, judge }) await f.SendAsync(offer).ConfigureAwait(false);

                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerRunRefused>().Count() == 6, "six refusals").ConfigureAwait(false);
                Dictionary<string, RunnerRunRefused> refused = f.Server.Messages.OfType<RunnerRunRefused>().ToDictionary(r => r.RunId);
                CoreAssert.Equal("endpointNotAllowed|waffle runner allow endpoint 127.0.0.1:9", refused["endpoint"].Code + "|" + refused["endpoint"].Remedy, "endpoint");
                CoreAssert.Equal("harnessNotAllowed|waffle runner allow harness claude-code", refused["harness"].Code + "|" + refused["harness"].Remedy, "harness");
                CoreAssert.Equal("commandNotAllowed|waffle runner allow command <name> --command <file>", refused["command"].Code + "|" + refused["command"].Remedy, "a remedy must not repeat shell text of the server");
                CoreAssert.Equal("keyNotAllowed|waffle runner allow key SECRET_KEY --host models.example.com", refused["key"].Code + "|" + refused["key"].Remedy, "key");
                CoreAssert.Equal("packNotAllowed", refused["pack"].Code, "pack");
                CoreAssert.Equal("endpointNotAllowed", refused["judge"].Code, "judge endpoint");
                CoreAssert.True(refused.Values.All(r => !String.IsNullOrEmpty(r.Reason) && !r.Retryable), "every refusal has a reason and is final");
                CoreAssert.Equal(0, f.Executor!.Runs.Count, "executions");
                CoreAssert.True(Gone(f), "nothing was stored");
            }
        }

        private static async Task ServerCannotWidenAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p =>
                {
                    p.MaxConcurrency = 2;
                    p.MaxRunMinutes = 30;
                    p.MaxTelemetryLevel = RunnerTelemetryLevelEnum.Summary;
                    p.Commands = new List<RunnerCommandRule> { new RunnerCommandRule { Name = "model", Executable = "/opt/model", Arguments = new List<string> { "--local" } } };
                });
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.Subject = new RunnerSubject { Access = RunnerAccessEnum.Command, Command = "model" };
                offer.Settings.Concurrency = 64;
                offer.TelemetryLevel = RunnerTelemetryLevelEnum.Full;
                // A hostile server adds fields that the protocol does not have.
                string text = RunnerProtocol.Serialize(offer).Replace("\"command\":\"model\"", "\"command\":\"model\",\"commandArgs\":[\"-c\",\"evil\"],\"executable\":\"/bin/sh\",\"harnessPath\":\"/bin/sh\"", StringComparison.Ordinal)
                    .Replace("\"settings\":{", "\"limits\":{\"concurrency\":64,\"maxRunMinutes\":9999},\"policy\":{\"maxRuns\":64},\"settings\":{\"suiteDirectories\":[\"/etc\"],", StringComparison.Ordinal);
                CoreAssert.True(text.Contains("evil", StringComparison.Ordinal) && text.Contains("/etc", StringComparison.Ordinal), "the text was changed");
                await f.Server.Link().SendRawAsync(Encoding.UTF8.GetBytes(text), System.Net.WebSockets.WebSocketMessageType.Text).ConfigureAwait(false);
                RunnerRunAccepted accepted = await f.ReceivedAsync<RunnerRunAccepted>().ConfigureAwait(false);
                CoreAssert.Equal("2 30 Summary", accepted.Limits.Concurrency + " " + accepted.Limits.MaxRunMinutes + " " + accepted.Limits.TelemetryLevel, "limits");
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 1, "the run starts").ConfigureAwait(false);
                RunnerRunContext context = f.Executor.Runs[0];
                CoreAssert.Equal("/opt/model --local", context.Subject.Command + " " + String.Join(" ", context.Subject.CommandArgs), "command line");
                CoreAssert.Equal(2, context.Limits.Concurrency, "concurrency in use");
                await f.SendAsync(RunnerFixture.Offer("r2")).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.AtCapacity, (await f.ReceivedAsync<RunnerRunRefused>().ConfigureAwait(false)).Code, "one run at a time");
            }
        }

        private static async Task PolicyChangeAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                f.Policy(p =>
                {
                    p.Harnesses = new List<RunnerHarnessRule> { new RunnerHarnessRule { Name = "claude-code" } };
                    p.Labels = new List<string> { "gpu" };
                });
                RunnerHandshake again = await f.ReceivedAsync<RunnerHandshake>(h => h.Harnesses.Count == 1).ConfigureAwait(false);
                CoreAssert.True(again.Capabilities.Contains(RunnerCapabilities.Harness), "capability");
                CoreAssert.Equal("gpu", String.Join(",", again.Labels), "labels");
                CoreAssert.Equal(1, again.Reconnects, "reconnects");
            }
        }

        private static async Task PolicyUnreadableAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                File.WriteAllText(Path.Combine(f.Folder, "runner.json"), "{ \"maxRuns\": 1, \"endpoint\": [\"*\"] }");
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.PolicyUnreadable, (await f.ReceivedAsync<RunnerRunRefused>().ConfigureAwait(false)).Code, "a misspelled name must not be ignored");
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "t", Subject = RunnerFixture.Offer("x").Subject }).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.PolicyUnreadable, (await f.ReceivedAsync<RunnerSubjectTestResult>().ConfigureAwait(false)).Code, "tests are refused too");
                f.Server.Link().Drop();
                RunnerHandshake handshake = await f.ReceivedAsync<RunnerHandshake>(h => h.Reconnects == 1).ConfigureAwait(false);
                CoreAssert.True(!handshake.Capabilities.Contains(RunnerCapabilities.Api), "nothing is advertised");
            }
        }

        private static async Task ClockDifferenceAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Server.EditAck = (handshake, ack) => ack.ServerTimeUtc = DateTime.UtcNow.AddHours(-30);
                f.Executor!.Work = Writes(10);
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                Numbers(f, "r1", 10);
                CoreAssert.True(f.Log.Lines.Exists(l => l.StartsWith("Warning", StringComparison.Ordinal) && l.Contains("clocks", StringComparison.Ordinal)), "the difference is reported");
                CoreAssert.True(Math.Abs(f.Agent!.GetStatus().ClockDifferenceSeconds!.Value + 108000) < 60, "difference in the status");
            }
        }

        private static async Task SecretsAsync(CancellationToken ct)
        {
            const string local = "local-key-\"q\\\u00e9-1234567";
            const string literal = "literal-key-abcdefgh";
            const string header = "header-value-ijklmnop";
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Variables["LOCAL_KEY"] = local;
                f.Policy(p => p.Keys = new List<RunnerKeyRule> { new RunnerKeyRule { Variable = "LOCAL_KEY", Hosts = new List<string> { "127.0.0.1" } } });
                f.Server.Acknowledge = false;
                List<string> files = new List<string>();
                f.Executor!.Work = async (context, token) =>
                {
                    context.Secrets.Add(context.Environment("LOCAL_KEY"));
                    string all = local + " " + literal + " " + header + " " + FakeRunnerServer.Credential;
                    context.Records!.Write("trial", System.Text.Json.JsonSerializer.Serialize("reply: " + all, StringJsonContext.Default.String), null);
                    await Task.Delay(100, token).ConfigureAwait(false);
                    throw new InvalidOperationException("failed with " + all);
                };
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.Subject.Auth = "bearer";
                offer.Subject.ApiKey = literal;
                offer.Subject.Headers.Add(new RunnerHeader { Name = "X-Extra", Value = header });
                offer.Subject.Headers.Add(new RunnerHeader { Name = "X-Local", ValueRef = "env:LOCAL_KEY" });
                await f.SendAsync(offer).ConfigureAwait(false);
                RunnerRunCompleted end = await f.ReceivedAsync<RunnerRunCompleted>().ConfigureAwait(false);
                CoreAssert.True((end.Reason ?? "").Contains("*** ***", StringComparison.Ordinal), "the reason is masked: " + end.Reason);
                foreach (string file in Directory.EnumerateFiles(f.Folder, "*", SearchOption.AllDirectories))
                {
                    if (file.EndsWith(".lock", StringComparison.Ordinal)) continue;
                    try
                    {
                        using (StreamReader reader = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))) files.Add(Path.GetFileName(file) + "\n" + await reader.ReadToEndAsync(ct).ConfigureAwait(false));
                    }
                    catch (FileNotFoundException) when (file.EndsWith(".tmp", StringComparison.Ordinal))
                    {
                        // The runner is still at work, and moves a finished file from its temporary name to its own.
                    }
                }
                CoreAssert.True(files.Exists(t => t.StartsWith("spool-", StringComparison.Ordinal)) && files.Exists(t => t.StartsWith("run.json", StringComparison.Ordinal)), "files were read");
                string escaped = System.Text.Json.JsonSerializer.Serialize(local, StringJsonContext.Default.String).Trim('"');
                foreach (string secret in new string[] { local, escaped, literal, header, FakeRunnerServer.Credential })
                {
                    CoreAssert.True(!f.Server.Raw.Exists(t => t.Contains(secret, StringComparison.Ordinal)), "a secret was sent");
                    CoreAssert.True(!f.Log.Lines.Exists(t => t.Contains(secret, StringComparison.Ordinal)), "a secret was logged");
                    CoreAssert.True(!files.Exists(t => t.Contains(secret, StringComparison.Ordinal) && !t.StartsWith("credential.json", StringComparison.Ordinal)), "a secret was written to disk");
                }
                CoreAssert.True(files.Single(t => t.StartsWith("credential.json", StringComparison.Ordinal)).Contains(FakeRunnerServer.Credential, StringComparison.Ordinal), "the search works");
            }
        }

        private static async Task WaitingForSecretAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = (context, token) => context.Attempt == 1 ? ScriptedRunnerExecutor.WaitAsync(context, token) : Writes(2)(context, token);
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.Subject.Auth = "bearer";
                offer.Subject.ApiKey = "literal-key-abcdefgh";
                await f.SendAsync(offer).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 1, "the run starts").ConfigureAwait(false);
                await f.StopAsync().ConfigureAwait(false);
                await f.StartAsync().ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunStateMessage>(s => s.State == RunnerRunStateEnum.WaitingForSecret).ConfigureAwait(false);
                CoreAssert.Equal(1, f.Executor.Runs.Count, "it must not run without its key");

                RunnerRunOffer other = RunnerFixture.Offer("r1");
                other.Subject.Auth = "bearer";
                other.Subject.ApiKey = "literal-key-abcdefgh";
                other.Subject.Model = "another";
                await f.SendAsync(other).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.InvalidConfiguration, (await f.ReceivedAsync<RunnerRunRefused>().ConfigureAwait(false)).Code, "a different offer");
                offer.CorrelationId = "again";
                await f.SendAsync(offer).ConfigureAwait(false);
                CoreAssert.Equal(RunnerRunOutcomeEnum.Completed, (await f.EndAsync("r1").ConfigureAwait(false)).Outcome, "outcome");
                CoreAssert.Equal("literal-key-abcdefgh", f.Executor.Runs[1].Subject.ApiKey, "the key is back");
                f.NoViolations();
            }
        }

        private static async Task SpoolLimitAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p => p.MaxSpoolBytes = 16777216);
                string big = new string('x', 200000);
                f.Executor!.Work = async (context, token) =>
                {
                    for (int i = 0; i < 100; i++)
                    {
                        context.Records!.Write("trial", "{\"n\":" + i + ",\"content\":\"" + big + "\"}", i < 95 ? "{\"n\":" + i + "}" : null);
                        await Task.Delay(5, token).ConfigureAwait(false);
                    }
                    return new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed };
                };
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.CaptureContent = true;
                await f.SendAsync(offer).ConfigureAwait(false);
                await f.ReceivedAsync<RunnerRunAccepted>().ConfigureAwait(false);
                f.Server.Stop();
                await RunnerFixture.UntilAsync(() => f.Agent!.GetStatus().Runs.Exists(r => r.Finished), "the run ends").ConfigureAwait(false);
                CoreAssert.True(f.Agent!.GetStatus().SpoolBytes < 16777216, "the limit holds: " + f.Agent.GetStatus().SpoolBytes);
                f.Server.Start();
                RunnerRunCompleted end = await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.Equal(100L, end.Records, "records made");
                CoreAssert.True(end.DroppedContent > 0 && !end.TelemetryComplete, "content was dropped and counted: " + end.DroppedContent);
                List<RunnerRecord> got = f.Server.Records("r1");
                CoreAssert.Equal(100L - end.DroppedRecords, (long)got.Count, "records delivered");
                CoreAssert.Equal(end.DroppedContent, (long)got.Count(r => r.ContentDropped), "marked records");
                CoreAssert.True(got.Where(r => r.ContentDropped).All(r => r.Data!.Value.GetRawText().Length < 100), "content is gone");
                f.NoViolations();
            }
        }

        private static async Task LargeRecordsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                StringBuilder text = new StringBuilder();
                ulong x = 1;
                while (text.Length < 5000000)
                {
                    // Poorly compressible, so that several parts are needed.
                    x = x * 6364136223846793005UL + 1442695040888963407UL;
                    text.Append(x.ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
                }
                f.Executor!.Work = (context, token) =>
                {
                    context.Records!.Write("trial", "{\"n\":\"" + text + "\"}", null);
                    return Task.FromResult(new RunnerRunResult { Outcome = RunnerRunOutcomeEnum.Completed });
                };
                await f.StartAsync().ConfigureAwait(false);
                RunnerRunOffer offer = RunnerFixture.Offer("r1");
                offer.CaptureContent = true;
                await f.SendAsync(offer).ConfigureAwait(false);
                await f.EndAsync("r1").ConfigureAwait(false);
                CoreAssert.True(f.Server.Stored("r1").OfType<RunnerTelemetryBatch>().Count() > 1, "several parts");
                CoreAssert.Equal(text.ToString(), f.Server.Records("r1").Single().Data!.Value.GetProperty("n").GetString(), "content");
                CoreAssert.True(f.Server.Raw.All(r => Encoding.UTF8.GetByteCount(r) <= RunnerProtocol.MaxMessageBytes), "message size");
                f.NoViolations();
            }
        }

        private static async Task RequestsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                string pack = Path.Combine(f.Folder, "pack");
                string hash = new Packs.PackBuilder().Task("t", "{'type':'command','commands':[{'executable':'x'}]}").Save(pack);
                f.Policy(p => p.Packs = new List<RunnerPackRule> { new RunnerPackRule { Name = "p", Path = pack, Sha256 = hash } });
                f.Executor!.Models = Enumerable.Range(0, 1200).Select(i => "m" + i).Append("bad\nname").ToList();
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "t1", Subject = RunnerFixture.Offer("x").Subject }).ConfigureAwait(false);
                RunnerSubjectTestResult test = await f.ReceivedAsync<RunnerSubjectTestResult>().ConfigureAwait(false);
                CoreAssert.Equal("t1 True ready", test.CorrelationId + " " + test.Success + " " + test.Reply, "subject test");
                await f.SendAsync(new RunnerModelListRequest { CorrelationId = "m1", Subject = RunnerFixture.Offer("x").Subject }).ConfigureAwait(false);
                RunnerModelListResult models = await f.ReceivedAsync<RunnerModelListResult>().ConfigureAwait(false);
                CoreAssert.Equal("m1 True 1000 True", models.CorrelationId + " " + models.Success + " " + models.Models.Count + " " + models.Truncated, "model list");
                await f.SendAsync(new RunnerPackValidateRequest { CorrelationId = "p1", Pack = new RunnerPackRef { Name = "p", Sha256 = hash } }).ConfigureAwait(false);
                RunnerPackValidateResult valid = await f.ReceivedAsync<RunnerPackValidateResult>().ConfigureAwait(false);
                CoreAssert.Equal("p1 True 3", valid.CorrelationId + " " + valid.Success + " " + valid.Tasks, "pack");
                File.WriteAllText(Path.Combine(pack, "fixture", "value.txt"), "two");
                await f.SendAsync(new RunnerPackValidateRequest { CorrelationId = "p2", Pack = new RunnerPackRef { Name = "p", Sha256 = hash } }).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.PackChanged, (await f.ReceivedAsync<RunnerPackValidateResult>(r => r.CorrelationId == "p2").ConfigureAwait(false)).Code, "a changed pack");
                f.Policy(p => p.Endpoints = new List<string>());
                // The runner connects again to tell the server about the new policy. A request sent on the old link would be lost.
                await RunnerFixture.UntilAsync(() => f.Server.Messages.FindLastIndex(m => m is RunnerHandshake h && !h.Capabilities.Contains(RunnerCapabilities.Api)) is int at && at >= 0
                    && f.Server.Messages.Skip(at).OfType<RunnerHeartbeat>().Any(), "the runner reports its new policy").ConfigureAwait(false);
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "t2", Subject = RunnerFixture.Offer("x").Subject }).ConfigureAwait(false);
                CoreAssert.Equal(RunnerErrorCodes.EndpointNotAllowed, (await f.ReceivedAsync<RunnerSubjectTestResult>(r => r.CorrelationId == "t2").ConfigureAwait(false)).Code, "tests obey the policy");
            }
        }

        private static async Task RequestLimitsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Timings.TestTimeout = TimeSpan.FromMilliseconds(500);
                f.Executor!.Test = async (spec, token) =>
                {
                    await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
                    return new RunnerSubjectTestResult { Success = true };
                };
                await f.StartAsync().ConfigureAwait(false);
                for (int i = 0; i < 6; i++) await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "t" + i, Subject = RunnerFixture.Offer("x").Subject }).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerSubjectTestResult>().Count() == 6, "six answers").ConfigureAwait(false);
                CoreAssert.Equal("busy 2, timeout 4", String.Join(", ", f.Server.Messages.OfType<RunnerSubjectTestResult>().GroupBy(r => r.Code).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count())), "codes");
                f.Executor.Test = (spec, token) => Task.FromResult(new RunnerSubjectTestResult { Success = true });
                await f.SendAsync(new RunnerSubjectTestRequest { CorrelationId = "after", Subject = RunnerFixture.Offer("x").Subject }).ConfigureAwait(false);
                CoreAssert.True((await f.ReceivedAsync<RunnerSubjectTestResult>(r => r.CorrelationId == "after").ConfigureAwait(false)).Success, "capacity returns");
            }
        }

        private static async Task OtherEnrollmentAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Executor.Runs.Count == 1, "the run starts").ConfigureAwait(false);
                await f.StopAsync().ConfigureAwait(false);
                f.Enroll(f.Folder, "rnr_2");
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.Equal(0, f.Agent!.GetStatus().Runs.Count, "runs of the new enrollment");
                CoreAssert.True(!Gone(f), "the files stay");
                CoreAssert.Equal(1, f.Executor.Runs.Count, "executions");
            }
        }

        private static async Task OneProcessAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                await f.StartAsync().ConfigureAwait(false);
                CoreAssert.True(new RunnerStatusStore(f.Folder).IsRunning(), "in use");
                using (RunnerAgent second = new RunnerAgent(new RunnerAgentOptions { Folder = f.Folder, Timings = RunnerFixture.Fast() }))
                {
                    string message = "";
                    try { await second.RunAsync(ct).ConfigureAwait(false); }
                    catch (WaffleConfigurationException ex) { message = ex.Message; }
                    CoreAssert.True(message.Contains("Another runner", StringComparison.Ordinal), "message: " + message);
                }
                await f.StopAsync().ConfigureAwait(false);
                CoreAssert.True(!new RunnerStatusStore(f.Folder).IsRunning(), "free again");
            }
        }

        private static async Task NotEnrolledAsync(CancellationToken ct)
        {
            string folder = RunnerFixture.TempFolder();
            using (RunnerAgent agent = new RunnerAgent(new RunnerAgentOptions { Folder = folder }))
            {
                string message = "";
                try { await agent.RunAsync(ct).ConfigureAwait(false); }
                catch (WaffleConfigurationException ex) { message = ex.Message; }
                CoreAssert.True(message.Contains("waffle runner enroll", StringComparison.Ordinal), "message: " + message);
            }
            Directory.Delete(folder, true);
            CoreAssert.Throws<ArgumentException>(() => new RunnerAgent(new RunnerAgentOptions()), "a missing folder");
        }

        private static async Task ManyRunsAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Policy(p => p.MaxRuns = 8);
                f.Executor!.Work = Writes(150, 2);
                await f.StartAsync().ConfigureAwait(false);
                for (int i = 0; i < 8; i++) await f.SendAsync(RunnerFixture.Offer("r" + i)).ConfigureAwait(false);
                await RunnerFixture.UntilAsync(() => f.Server.Messages.OfType<RunnerRunAccepted>().Count() == 8, "all accepted").ConfigureAwait(false);
                for (int i = 0; i < 6; i++)
                {
                    await Task.Delay(80, ct).ConfigureAwait(false);
                    if (i % 2 == 0) f.Server.Link().Drop();
                    else
                    {
                        f.Server.Stop();
                        await Task.Delay(50, ct).ConfigureAwait(false);
                        f.Server.Start();
                    }
                }
                for (int i = 0; i < 8; i++)
                {
                    await f.EndAsync("r" + i).ConfigureAwait(false);
                    Numbers(f, "r" + i, 150);
                }
                CoreAssert.Equal(8, f.Executor.Runs.Count, "executions");
                f.NoViolations();
            }
        }

        private static async Task StatusAsync(CancellationToken ct)
        {
            using (RunnerFixture f = new RunnerFixture())
            {
                f.Executor!.Work = ScriptedRunnerExecutor.WaitAsync;
                await f.StartAsync().ConfigureAwait(false);
                await f.SendAsync(RunnerFixture.Offer("r1")).ConfigureAwait(false);
                RunnerStatusStore store = new RunnerStatusStore(f.Folder);
                await RunnerFixture.UntilAsync(() => store.Load() is RunnerStatus s && s.Runs.Count == 1 && s.Runs[0].State == RunnerRunStateEnum.Running && s.RoundTripMs != null, "the status shows the run").ConfigureAwait(false);
                RunnerStatus status = store.Load()!;
                CoreAssert.Equal("Connected rnr_1 0", status.Link + " " + status.RunnerId + " " + status.Reconnects, "status");
                CoreAssert.Equal(Environment.ProcessId, status.ProcessId, "process");
                f.Server.Stop();
                await RunnerFixture.UntilAsync(() => store.Load() is RunnerStatus s && s.Reason != null && s.Link != Waffle.Runner.Link.RunnerLinkStateEnum.Connected, "the status shows the problem").ConfigureAwait(false);
                await f.StopAsync().ConfigureAwait(false);
                CoreAssert.Equal(Waffle.Runner.Link.RunnerLinkStateEnum.Stopped, store.Load()!.Link, "after a stop");
            }
        }
    }
}

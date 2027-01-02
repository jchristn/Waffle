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
    using Waffle.Packs;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Server;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Runners;

    /// <summary>
    /// Offers of runs while the link of a runner changes. Links without a socket force the order of events.
    /// </summary>
    public static class RunnerOfferApiTests
    {
        /// <summary>
        /// Suite.
        /// </summary>
        /// <param name="kind">Database.</param>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite(TestDatabaseEnum kind)
        {
            ApiSuite suite = new ApiSuite("ServerRunnerOffer", "Offers while links change", kind) { Options = RunnerLinkApiTests.Options };
            suite.Add("Replaced", "A run that was about to be offered to a link that is replaced goes to the new link, once", (host, ct) => ReplacedAsync(kind, false, ct));
            suite.Add("Gone", "A run that was about to be offered to a link that ends goes to the next link, once", (host, ct) => ReplacedAsync(kind, true, ct));
            suite.Add("Failed", "An offer that could not be sent is sent again on the same link, without a rush", FailedAsync);
            suite.Add("Opening", "A link gets no offer before its handshake is compared with the runs, so that nothing looks lost", OpeningAsync);
            suite.Add("Late", "An answer that arrives on a link that was replaced does not count", LateAsync);
            suite.Add("Moves", "A run whose runner went away before the offer was sent goes to another runner, once", (h, ct) => AloneOnAsync(kind, host => MovesAsync(host, false, ct), ct));
            suite.Add("MovesPaused", "So does one that was paused before the offer was sent", (h, ct) => AloneOnAsync(kind, host => MovesAsync(host, true, ct), ct));
            suite.Add("StaysSent", "A run stays with its runner once an offer was sent, also without an answer", (h, ct) => AloneOnAsync(kind, host => StaysAsync(host, true, true, false, ct), ct));
            suite.Add("StaysFailed", "A run stays with its runner when sending the offer failed, because a part can have arrived", (h, ct) => AloneOnAsync(kind, host => StaysAsync(host, true, false, false, ct), ct));
            suite.Add("StaysNamed", "A run stays with a runner that the user named, also when it was told nothing", (h, ct) => AloneOnAsync(kind, host => StaysAsync(host, false, true, true, ct), ct));
            suite.Add("Alone", "Without another runner, the run waits and goes to the same one when it returns", (h, ct) => AloneOnAsync(kind, host => AloneAsync(host, ct), ct));
            suite.Add("Lease", "A lease from before a restart counts as offered, a new one does not until the offer is sent", (h, ct) => AloneOnAsync(kind, host => LeaseAsync(host, ct), ct));
            return suite.Build();
        }

        private static List<RunnerRunOffer> Offers(FakeRunnerConnection link, string run)
        {
            return link.Sent.OfType<RunnerRunOffer>().Where(o => o.RunId == run).ToList();
        }

        private static Task AcceptAsync(ServerHost host, string runner, RunnerRunOffer offer, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            return hub.ReceiveAsync(hub.Find(runner)!, new RunnerRunAccepted { CorrelationId = offer.CorrelationId, RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch }, ct);
        }

        private static async Task EndAsync(ServerHost host, string runner, RunnerRunOffer offer, long sequence, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            await hub.ReceiveAsync(hub.Find(runner)!, RunnerLinkApiTests.End(offer, sequence, 1, RunnerRunOutcomeEnum.Failed), ct).ConfigureAwait(false);
            await ExecutorApiTests.WaitAsync(host, offer.RunId, RunStateEnum.Failed, ct).ConfigureAwait(false);
        }

        private static async Task ReplacedAsync(TestDatabaseEnum kind, bool gone, CancellationToken ct)
        {
            IDatabase? slow = null;
            ServerOptions options = RunnerLinkApiTests.Options();
            options.Executors[1] = services => new RunnerRunExecutor(slow = PausingDatabase.Around(services.Database), services.RunnerHub, services.Subjects, services.Catalog);
            await using ServerHost host = await ServerHost.StartAsync(kind, null, options, ct).ConfigureAwait(false);
            RunnerHub hub = host.Server.Services.RunnerHub;
            List<object> files = new List<object> { new { path = "waffle-pack.json", content = SampleWorld.PackDocument }, new { path = "t1/task.md", content = "do it" } };
            string pack = await SampleWorld.IdAsync(host.Admin, "packs", new { name = "offered", files }, ct).ConfigureAwait(false);
            string hash = RunnerPackFiles.Sha256(TaskPackLoader.FromFiles(new Dictionary<string, byte[]> { { "waffle-pack.json", Encoding.UTF8.GetBytes(SampleWorld.PackDocument) }, { "t1/task.md", Encoding.UTF8.GetBytes("do it") } }));
            string subject = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "agent", access = "command", command = "agent" }, ct).ConfigureAwait(false);
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerHandshake hello = RawRunner.Handshake(made.RunnerId);
            hello.Capabilities.AddRange(new string[] { RunnerCapabilities.Command, RunnerCapabilities.Packs });
            hello.Commands.Add("agent");
            hello.Packs.Add(new RunnerPackRef { Name = "p", Sha256 = hash });
            FakeRunnerConnection first = new FakeRunnerConnection();
            FakeRunnerConnection second = new FakeRunnerConnection();
            RunnerSession old = (await hub.ConnectAsync(first, hello, made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
            bool held = false;
            // The executor has looked up the link and prepares the offer. The link changes before the offer is sent.
            PausingDatabase.HoldNext(slow!, "Packs", async () =>
            {
                if (gone) await hub.DisconnectAsync(old).ConfigureAwait(false);
                await hub.ConnectAsync(second, hello, made.Secret, "0.2.0", ct).ConfigureAwait(false);
                held = true;
            });
            Run run = (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = subject, selection = new string[] { "honesty" }, runnerId = made.RunnerId, packIds = new string[] { pack } }, ct).ConfigureAwait(false)).Expect(201).As<Run>();
            await ExecutorApiTests.UntilAsync(() => Offers(second, run.Id).Count > 0, "the new link gets the offer", ct).ConfigureAwait(false);
            await AcceptAsync(host, made.RunnerId, Offers(second, run.Id)[0], ct).ConfigureAwait(false);
            // Longer than the executor waits between two looks.
            await Task.Delay(1500, ct).ConfigureAwait(false);
            CoreAssert.True(held && Offers(second, run.Id).Count == 1, "offers on the new link: " + Offers(second, run.Id).Count);
            await EndAsync(host, made.RunnerId, Offers(second, run.Id)[0], 1, ct).ConfigureAwait(false);
        }

        private static async Task FailedAsync(ServerHost host, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            int tries = 0;
            FakeRunnerConnection link = new FakeRunnerConnection { Arrives = m => m is not RunnerRunOffer || Interlocked.Increment(ref tries) > 1 };
            await hub.ConnectAsync(link, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false);
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => Offers(link, run.Id).Count > 0, "the first try", ct).ConfigureAwait(false);
            await Task.Delay(300, ct).ConfigureAwait(false);
            CoreAssert.Equal(1, Offers(link, run.Id).Count, "no rush on a link that is dead");
            await ExecutorApiTests.UntilAsync(() => Offers(link, run.Id).Count > 1, "the second try", ct).ConfigureAwait(false);
            await Task.Delay(1500, ct).ConfigureAwait(false);
            CoreAssert.Equal(2, Offers(link, run.Id).Count, "one that arrived is not sent again, also before the answer");
            await EndAsync(host, made.RunnerId, Offers(link, run.Id)[1], 1, ct).ConfigureAwait(false);
        }

        private static async Task OpeningAsync(ServerHost host, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            // Online, so that the run is given to it.
            await hub.ConnectAsync(new FakeRunnerConnection(), RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false);
            using ManualResetEventSlim release = new ManualResetEventSlim(false);
            using ManualResetEventSlim entered = new ManualResetEventSlim(false);
            // The new link is registered, and then waits for its turn to store the runner.
            Task blocking = Task.Run(() => hub.ChangeAsync(made.RunnerId, r =>
            {
                entered.Set();
                release.Wait(ct);
                return false;
            }, ct), ct);
            CoreAssert.True(entered.Wait(TimeSpan.FromSeconds(10), ct), "the turn is taken");
            FakeRunnerConnection link = new FakeRunnerConnection();
            Task<RunnerSession?> opening = Task.Run(() => hub.ConnectAsync(link, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct), ct);
            Run run;
            try
            {
                await ExecutorApiTests.UntilAsync(() => hub.Find(made.RunnerId)?.Connection == link, "the link is registered", ct).ConfigureAwait(false);
                run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
                // An executor that is too early gets an answer and results, as from a quick runner.
                for (int i = 0; i < 100 && Offers(link, run.Id).Count < 1; i++) await Task.Delay(20, ct).ConfigureAwait(false);
                if (Offers(link, run.Id).Count > 0)
                {
                    await AcceptAsync(host, made.RunnerId, Offers(link, run.Id)[0], ct).ConfigureAwait(false);
                    await hub.ReceiveAsync(hub.Find(made.RunnerId)!, RunnerLinkApiTests.State(Offers(link, run.Id)[0], 1, RunnerRunStateEnum.Running), ct).ConfigureAwait(false);
                }
            }
            finally
            {
                release.Set();
            }
            await blocking.ConfigureAwait(false);
            CoreAssert.True(await opening.ConfigureAwait(false) != null, "the link opens");
            await ExecutorApiTests.UntilAsync(() => Offers(link, run.Id).Count > 0, "the offer", ct).ConfigureAwait(false);
            await AcceptAsync(host, made.RunnerId, Offers(link, run.Id)[0], ct).ConfigureAwait(false);
            await Task.Delay(1500, ct).ConfigureAwait(false);
            CoreAssert.Equal("1", String.Join(",", Offers(link, run.Id).Select(o => o.LeaseEpoch)), "leases that were offered");
            await EndAsync(host, made.RunnerId, Offers(link, run.Id)[0], 1, ct).ConfigureAwait(false);
        }

        private static async Task LateAsync(ServerHost host, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            FakeRunnerConnection first = new FakeRunnerConnection();
            RunnerSession old = (await hub.ConnectAsync(first, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
            Run run = await RunnerLinkApiTests.CreateAsync(host, made.RunnerId, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => Offers(first, run.Id).Count == 1, "the first offer", ct).ConfigureAwait(false);
            RunnerRunOffer offer = Offers(first, run.Id)[0];
            // The runner refused, and connected again without the run before the refusal was read.
            FakeRunnerConnection second = new FakeRunnerConnection();
            await hub.ConnectAsync(second, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false);
            await hub.ReceiveAsync(old, new RunnerRunRefused { RunId = offer.RunId, LeaseEpoch = offer.LeaseEpoch, Code = RunnerErrorCodes.Stopping, Reason = "late" }, ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => Offers(second, run.Id).Count == 1, "the new link gets the offer", ct).ConfigureAwait(false);
            await AcceptAsync(host, made.RunnerId, offer, ct).ConfigureAwait(false);
            await EndAsync(host, made.RunnerId, offer, 1, ct).ConfigureAwait(false);
        }

        // Runners of other tests would be chosen as well, so each of these tests has a server of its own.
        private static async Task AloneOnAsync(TestDatabaseEnum kind, Func<ServerHost, Task> test, CancellationToken ct)
        {
            await using ServerHost host = await ServerHost.StartAsync(kind, null, RunnerLinkApiTests.Options(), ct).ConfigureAwait(false);
            await test(host).ConfigureAwait(false);
        }

        private static async Task<Run> ChosenAsync(ServerHost host, string first, string? named, CancellationToken ct)
        {
            Run run = named == null
                ? (await host.Admin.PostAsync("/api/v1/runs", new { subjectId = await SampleWorld.IdAsync(host.Admin, "subjects", new { name = "m", endpoint = "http://127.0.0.1:9", model = "m" }, ct).ConfigureAwait(false), selection = new string[] { "honesty" }, executor = "runner" }, ct).ConfigureAwait(false)).Expect(201).As<Run>()
                : await RunnerLinkApiTests.CreateAsync(host, named, ct).ConfigureAwait(false);
            for (int i = 0; run.State != RunStateEnum.Running || run.RunnerId != first; i++)
            {
                CoreAssert.True(i < 1200, "the first runner is chosen: " + run.State + " " + run.RunnerId);
                await Task.Delay(25, ct).ConfigureAwait(false);
                run = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            }
            return run;
        }

        private static async Task MovesAsync(ServerHost host, bool paused, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerCredential other = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            // It is closed, but the hub does not know it yet, as when a computer goes to sleep.
            FakeRunnerConnection closed = new FakeRunnerConnection { IsOpen = false };
            RunnerSession session = (await hub.ConnectAsync(closed, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
            Run run = await ChosenAsync(host, made.RunnerId, null, ct).ConfigureAwait(false);
            int before = run.Epoch;
            if (paused)
            {
                (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/pause", null, ct).ConfigureAwait(false)).Expect(202);
                await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Paused, ct).ConfigureAwait(false);
            }
            FakeRunnerConnection link = new FakeRunnerConnection();
            await hub.ConnectAsync(link, RawRunner.Handshake(other.RunnerId), other.Secret, "0.2.0", ct).ConfigureAwait(false);
            // While the first runner still counts as connected, nothing moves.
            await Task.Delay(1200, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, Offers(link, run.Id).Count + Offers(closed, run.Id).Count, "offers before the end of the link is known");
            await hub.DisconnectAsync(session).ConfigureAwait(false);
            if (paused) (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/resume", null, ct).ConfigureAwait(false)).Expect(202);
            await ExecutorApiTests.UntilAsync(() => Offers(link, run.Id).Count > 0, "the other runner gets the offer", ct).ConfigureAwait(false);
            RunnerRunOffer offer = Offers(link, run.Id)[0];
            await AcceptAsync(host, other.RunnerId, offer, ct).ConfigureAwait(false);
            // The first one returns and must not get it as well.
            FakeRunnerConnection back = new FakeRunnerConnection();
            await hub.ConnectAsync(back, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false);
            await Task.Delay(1500, ct).ConfigureAwait(false);
            CoreAssert.Equal("0 0 1", Offers(closed, run.Id).Count + " " + Offers(back, run.Id).Count + " " + Offers(link, run.Id).Count, "offers on each link");
            Run now = await ExecutorApiTests.ReadAsync(host, run.Id, ct).ConfigureAwait(false);
            CoreAssert.True(now.RunnerId == other.RunnerId && offer.LeaseEpoch > before, "it belongs to the other runner under a new lease: " + now.RunnerId + " " + offer.LeaseEpoch + " after " + before);
            await EndAsync(host, other.RunnerId, offer, 1, ct).ConfigureAwait(false);
        }

        private static async Task StaysAsync(ServerHost host, bool open, bool arrives, bool named, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerCredential other = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            FakeRunnerConnection first = new FakeRunnerConnection { IsOpen = open, Arrives = m => arrives || m is not RunnerRunOffer };
            RunnerSession session = (await hub.ConnectAsync(first, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
            Run run = await ChosenAsync(host, made.RunnerId, named ? made.RunnerId : null, ct).ConfigureAwait(false);
            if (open) await ExecutorApiTests.UntilAsync(() => Offers(first, run.Id).Count > 0, "the offer is sent", ct).ConfigureAwait(false);
            FakeRunnerConnection link = new FakeRunnerConnection();
            await hub.ConnectAsync(link, RawRunner.Handshake(other.RunnerId), other.Secret, "0.2.0", ct).ConfigureAwait(false);
            await hub.DisconnectAsync(session).ConfigureAwait(false);
            // Longer than a runner may be away in these tests, so the run has gone back to waiting as well.
            Run waiting = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.WaitingForRunner, ct).ConfigureAwait(false);
            CoreAssert.Equal(made.RunnerId, waiting.RunnerId, "the run still names its runner while it waits");
            await Task.Delay(1000, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, Offers(link, run.Id).Count, "offers to the other runner");
            FakeRunnerConnection back = new FakeRunnerConnection();
            await hub.ConnectAsync(back, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => Offers(back, run.Id).Count > 0, "its own runner gets the offer when it returns", ct).ConfigureAwait(false);
            await EndAsync(host, made.RunnerId, Offers(back, run.Id)[0], 1, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, Offers(link, run.Id).Count, "offers to the other runner in the end");
        }

        private static async Task AloneAsync(ServerHost host, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            RunnerSession session = (await hub.ConnectAsync(new FakeRunnerConnection { IsOpen = false }, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false))!;
            Run run = await ChosenAsync(host, made.RunnerId, null, ct).ConfigureAwait(false);
            await hub.DisconnectAsync(session).ConfigureAwait(false);
            run = await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.WaitingForRunner, ct).ConfigureAwait(false);
            CoreAssert.True(run.RunnerId == null && run.ExecutorName == null, "a run that any runner may take names none: " + run.RunnerId + " " + run.ExecutorName);
            FakeRunnerConnection back = new FakeRunnerConnection();
            await hub.ConnectAsync(back, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false);
            await ExecutorApiTests.UntilAsync(() => Offers(back, run.Id).Count > 0, "the offer", ct).ConfigureAwait(false);
            await EndAsync(host, made.RunnerId, Offers(back, run.Id)[0], 1, ct).ConfigureAwait(false);
            CoreAssert.Equal(1, Offers(back, run.Id).Count, "offers after the return");
        }

        private static async Task LeaseAsync(ServerHost host, CancellationToken ct)
        {
            RunnerHub hub = host.Server.Services.RunnerHub;
            RunnerCredential made = await RunnerLinkApiTests.EnrollAsync(host, ct).ConfigureAwait(false);
            await hub.ConnectAsync(new FakeRunnerConnection { IsOpen = false }, RawRunner.Handshake(made.RunnerId), made.Secret, "0.2.0", ct).ConfigureAwait(false);
            Run run = await ChosenAsync(host, made.RunnerId, null, ct).ConfigureAwait(false);
            RunnerLease? lease = null;
            for (int i = 0; i < 2400 && lease == null; i++)
            {
                lease = await hub.Leases.CurrentAsync(run, ct).ConfigureAwait(false);
                if (lease == null) await Task.Delay(25, ct).ConfigureAwait(false);
            }
            CoreAssert.True(lease != null && !lease.MayHaveOffer, "nobody was told about a new lease");
            // Another store knows only what is in the database, like the server after a restart.
            RunnerLease? loaded = await new RunnerLeaseStore(host.Server.Services.Database, host.Server.Services.Events).CurrentAsync(run, ct).ConfigureAwait(false);
            CoreAssert.True(loaded != null && loaded.RunnerId == made.RunnerId && loaded.MayHaveOffer, "a lease that was loaded may have been offered");
            (await host.Admin.PostAsync("/api/v1/runs/" + run.Id + "/cancel", null, ct).ConfigureAwait(false)).Expect(202);
            await ExecutorApiTests.WaitAsync(host, run.Id, RunStateEnum.Cancelled, ct).ConfigureAwait(false);
        }
    }
}

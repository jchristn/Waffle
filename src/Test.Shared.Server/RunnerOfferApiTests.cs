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
    }
}

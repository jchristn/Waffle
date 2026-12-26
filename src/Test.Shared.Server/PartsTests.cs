namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Packs;
    using Test.Shared.Server.Support;
    using Test.Shared.Telemetry;
    using Touchstone.Core;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Content;
    using Waffle.Server.Core.Database;
    using Waffle.Server.Core.Endpoints;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Responses;
    using Waffle.Server.Core.Runs;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Parts of the server that need no HTTP: address rules, content store, event hub and choice of an executor.
    /// </summary>
    public static class PartsTests
    {
        private const string _Suite = "ServerParts";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Parts of the server", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Addresses", "Every form of a dangerous address is refused and others are not", Addresses),
                ServerSuites.Case(_Suite, "Names", "One dangerous address of a name is enough to refuse it", NamesAsync),
                ServerSuites.Case(_Suite, "SilentAddress", "An address that swallows connections is noticed early, and every other problem is left to the request", SilentAddressAsync),
                ServerSuites.Case(_Suite, "Content", "Content is stored once per tenant, comes back unchanged and is checked", ContentAsync),
                ServerSuites.Case(_Suite, "ContentConcurrency", "Many writers of the same content do not disturb each other", ContentConcurrencyAsync),
                ServerSuites.Case(_Suite, "Hub", "The event hub keeps order and tells a slow client that it lost events", Hub),
                ServerSuites.Case(_Suite, "Router", "The router prefers what can start now and gives reasons", RouterAsync),
                ServerSuites.Case(_Suite, "PausingLimiter", "A run is held back by a pause with a lease for each request and with one for the whole run", ct => HostTelemetryTests.PausedRunAsync((gate, shared) => new PausingLimiter(gate, shared), ct)),
                ServerSuites.Case(_Suite, "Outcome", "An outcome must be an end or a pause, with a report when results are claimed", Outcome),
                ServerSuites.Case(_Suite, "PackRows", "Results of packs become rows that count trials from 1, with bounded texts", Rows),
                ServerSuites.Case(_Suite, "PrivateFiles", "The database and content can be read by the account of the server only", PrivateFilesAsync)
            });
        }

        private static Task Addresses(CancellationToken ct)
        {
            Dictionary<string, string?> expected = new Dictionary<string, string?>
            {
                { "169.254.169.254", "metadata" }, { "::ffff:169.254.169.254", "metadata" }, { "64:ff9b::a9fe:a9fe", "metadata" }, { "2002:a9fe:a9fe::1", "metadata" }, { "::169.254.169.254", "metadata" }, { "fd00:ec2::254", "metadata" },
                { "169.254.0.1", "linkLocal" }, { "fe80::1", "linkLocal" }, { "0.0.0.0", "unspecified" }, { "::", "unspecified" }, { "224.0.0.1", "multicast" }, { "ff02::1", "multicast" }, { "255.255.255.255", "multicast" },
                { "127.0.0.1", null }, { "::1", null }, { "10.0.0.5", null }, { "192.168.1.1", null }, { "8.8.8.8", null }, { "2606:4700::1111", null }, { "169.253.1.1", null }
            };
            foreach (KeyValuePair<string, string?> item in expected) CoreAssert.Equal(item.Value, EndpointGuard.Refusal(IPAddress.Parse(item.Key)), item.Key);
            return Task.CompletedTask;
        }

        private static async Task SilentAddressAsync(CancellationToken ct)
        {
            EndpointGuard guard = new EndpointGuard(new SecuritySettings());
            Uri uri = new Uri("http://10.0.0.5:11434/v1");
            TimeSpan limit = TimeSpan.FromMilliseconds(50);
            int port = 0;
            CoreAssert.True(await new ConnectionCheck(guard, limit, (addresses, p, token) => { port = p; return Task.Delay(Timeout.Infinite, token); }).IsSilentAsync(uri, ct).ConfigureAwait(false), "an address that swallows connections");
            CoreAssert.Equal(11434, port, "port");
            CoreAssert.True(!await new ConnectionCheck(guard, limit, (addresses, p, token) => Task.CompletedTask).IsSilentAsync(uri, ct).ConfigureAwait(false), "an address that accepts");
            CoreAssert.True(!await new ConnectionCheck(guard, ConnectionCheck.MaxLimit, (addresses, p, token) => throw new SocketException((int)SocketError.ConnectionRefused)).IsSilentAsync(uri, ct).ConfigureAwait(false), "an address that refuses");
            CoreAssert.True(!await new ConnectionCheck(guard, limit, (addresses, p, token) => throw new InvalidOperationException("A blocked address was called.")).IsSilentAsync(new Uri("http://169.254.169.254/"), ct).ConfigureAwait(false), "a blocked address is not called");
            using (CancellationTokenSource stop = new CancellationTokenSource())
            {
                ConnectionCheck check = new ConnectionCheck(guard, ConnectionCheck.MaxLimit, (addresses, p, token) => { stop.Cancel(); return Task.Delay(Timeout.Infinite, token); });
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => check.IsSilentAsync(uri, stop.Token), "a caller who gives up").ConfigureAwait(false);
            }
            CoreAssert.Equal(TimeSpan.FromSeconds(4), new ConnectionCheck(guard).Limit, "default limit");
            foreach (TimeSpan wrong in new[] { TimeSpan.Zero, TimeSpan.FromSeconds(-1), TimeSpan.FromSeconds(16) })
            {
                CoreAssert.Throws<ArgumentOutOfRangeException>(() => new ConnectionCheck(guard, wrong), "a limit of " + wrong);
            }
        }

        private static async Task NamesAsync(CancellationToken ct)
        {
            SecuritySettings settings = new SecuritySettings();
            EndpointGuard guard = new EndpointGuard(settings, (host, token) => Task.FromResult(new IPAddress[] { IPAddress.Parse("8.8.8.8"), IPAddress.Parse(host == "bad.test" ? "169.254.169.254" : "8.8.4.4") }));
            CoreAssert.Equal(2, (await guard.ResolveAsync("good.test", ct).ConfigureAwait(false)).Count, "addresses of a good name");
            await ServerAssert.CodeAsync("endpointBlocked", () => guard.ResolveAsync("bad.test", ct), "a bad name").ConfigureAwait(false);
            settings.AllowedEndpointHosts = new List<string> { "good.test" };
            await ServerAssert.CodeAsync("endpointBlocked", () => guard.ResolveAsync(guard.CheckUrl("https://other.test/v1"), ct), "a host outside the list").ConfigureAwait(false);
            await guard.ResolveAsync(guard.CheckUrl("https://good.test/v1"), ct).ConfigureAwait(false);
        }

        private static async Task ContentAsync(CancellationToken ct)
        {
            string folder = Directory.CreateTempSubdirectory("waffle-content-").FullName;
            try
            {
                ContentStore store = new ContentStore(folder);
                byte[] data = Encoding.UTF8.GetBytes(String.Concat(Enumerable.Repeat("waffle \u00e9 ", 10000)));
                ContentItem first = await store.WriteAsync("ten_a", data, ct).ConfigureAwait(false);
                ContentItem again = await store.WriteAsync("ten_a", data, ct).ConfigureAwait(false);
                CoreAssert.Equal(first.Hash, again.Hash, "hash");
                string[] files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
                CoreAssert.True(files.Length == 1 && new FileInfo(files[0]).Length < data.Length / 10, "one packed file: " + files.Length);
                await store.WriteAsync("ten_b", data, ct).ConfigureAwait(false);
                using (MemoryStream memory = new MemoryStream())
                {
                    using (Stream stream = store.Open("ten_a", first.Hash)!) await stream.CopyToAsync(memory, ct).ConfigureAwait(false);
                    CoreAssert.True(memory.ToArray().SequenceEqual(data), "content");
                }
                CoreAssert.True(store.Open("ten_c", first.Hash) == null, "another tenant has no such content");
                foreach (string bad in new string[] { "../../etc/passwd", "", "zz" }) CoreAssert.Throws<ArgumentException>(() => store.Open("ten_a", bad), "hash " + bad);
                CoreAssert.Throws<ArgumentException>(() => store.Open("../x", first.Hash), "tenant with a path");
                CoreAssert.True(!await store.DeleteAsync("ten_a", first.Hash, DateTime.UtcNow.AddHours(-1), ct).ConfigureAwait(false), "a file in use just now stays");
                CoreAssert.True(await store.DeleteAsync("ten_a", first.Hash, DateTime.UtcNow.AddHours(1), ct).ConfigureAwait(false) && store.Open("ten_a", first.Hash) == null, "deleted");
                await store.DeleteTenantAsync("ten_b", ct).ConfigureAwait(false);
                CoreAssert.True(store.Open("ten_b", first.Hash) == null, "deleted with its tenant");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static async Task ContentConcurrencyAsync(CancellationToken ct)
        {
            string folder = Directory.CreateTempSubdirectory("waffle-content-").FullName;
            try
            {
                ContentStore store = new ContentStore(folder);
                byte[] data = Encoding.UTF8.GetBytes(new string('w', 300000));
                await Task.WhenAll(Enumerable.Range(0, 40).Select(async i =>
                {
                    ContentItem item = await store.WriteAsync("ten_a", data, ct).ConfigureAwait(false);
                    CoreAssert.Equal(data.Length, (await store.ReadTextAsync("ten_a", item.Hash, ct).ConfigureAwait(false))!.Length, "read after write");
                })).ConfigureAwait(false);
                CoreAssert.Equal(1, Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Length, "no temporary files are left");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static Task Hub(CancellationToken ct)
        {
            EventHub hub = new EventHub();
            using EventSubscription slow = hub.Subscribe("ten_a", RoleEnum.Viewer);
            using EventSubscription system = hub.Subscribe(null, RoleEnum.SystemAdministrator);
            for (int i = 0; i < EventHub.Capacity + 1500; i++) hub.Publish("x", "ten_a", null, new { i });
            CoreAssert.True(slow.TakeLost() && !slow.TakeLost(), "a slow client learns once that events are lost");
            long last = 0;
            while (slow.Reader.TryRead(out ServerEvent? item))
            {
                CoreAssert.True(item.Sequence > last, "order");
                last = item.Sequence;
            }
            CoreAssert.True(!hub.Configure(slow, new List<string>(), new List<string>(), 1, hub.InstanceId), "events that are no longer kept");
            CoreAssert.True(hub.Configure(slow, new List<string>(), new List<string>(), hub.Sequence - 5, hub.InstanceId) && slow.Reader.Count == 5, "replay");
            while (system.Reader.TryRead(out _)) continue;
            hub.Publish("secret", null, null, new { }, RoleEnum.SystemAdministrator);
            CoreAssert.True(system.Reader.Count == 1 && slow.Reader.Count == 5, "an event for system administrators");
            return Task.CompletedTask;
        }

        private static async Task RouterAsync(CancellationToken ct)
        {
            RunsSettings settings = new RunsSettings();
            FakeRunnerLink runners = new FakeRunnerLink();
            ExecutorRouter router = new ExecutorRouter(settings, new List<IRunExecutor> { new ScriptedExecutor(), runners });
            RunWork easy = new RunWork("ten_a");
            RunWork pack = new RunWork("ten_a") { HasPacks = true };
            CoreAssert.Equal("server", (await router.ChooseAsync(easy, ct).ConfigureAwait(false)).Executor, "the server comes first");
            CoreAssert.Equal("noRunner", (await ServerAssert.CodeAsync("noExecutor", () => router.ChooseAsync(pack, ct), "no runner").ConfigureAwait(false)).Parameters["reason"], "reason without runners");
            runners.Options.Add(new RunExecutorOption { Executor = "runner", RunnerId = "rnr_1", Name = "one", Reason = "busy" });
            CoreAssert.Equal("busy", (await ServerAssert.CodeAsync("noExecutor", () => router.ChooseAsync(pack, ct), "busy").ConfigureAwait(false)).Parameters["reason"], "reason of the runner");
            runners.Options.Add(new RunExecutorOption { Executor = "runner", RunnerId = "rnr_2", Name = "two", Reason = ExecutorRouter.OfflineReason });
            CoreAssert.True((await router.ChooseAsync(pack, ct).ConfigureAwait(false)).RunnerId == "rnr_2", "a runner that may come back");
            runners.Options.Add(new RunExecutorOption { Executor = "runner", RunnerId = "rnr_3", Name = "three", Eligible = true });
            CoreAssert.True((await router.ChooseAsync(pack, ct).ConfigureAwait(false)).RunnerId == "rnr_3", "a runner that can start now");
            CoreAssert.True((await router.ChooseAsync(new RunWork("ten_a") { RunnerId = "rnr_2" }, ct).ConfigureAwait(false)).RunnerId == "rnr_2", "the runner asked for");
            await ServerAssert.CodeAsync("noExecutor", () => router.ChooseAsync(new RunWork("ten_a") { Executor = "server", HasPacks = true }, ct), "packs never run on the server").ConfigureAwait(false);
            settings.ServerExecutor = false;
            CoreAssert.True((await router.ChooseAsync(easy, ct).ConfigureAwait(false)).Executor == "runner" && !router.ServerAvailable, "runners take over when the server's executor is off");
        }

        private static Task Outcome(CancellationToken ct)
        {
            foreach (RunStateEnum bad in new RunStateEnum[] { RunStateEnum.Queued, RunStateEnum.Running, RunStateEnum.Pausing, RunStateEnum.Cancelling }) CoreAssert.Throws<ArgumentOutOfRangeException>(() => new RunOutcome(bad, null), "outcome " + bad);
            CoreAssert.Throws<ArgumentNullException>(() => new RunOutcome(RunStateEnum.Completed, null), "completed without a report");
            CoreAssert.Equal(RunStateEnum.Paused, new RunOutcome(RunStateEnum.Paused, null).State, "paused");
            return Task.CompletedTask;
        }

        private static Task Rows(CancellationToken ct)
        {
            Waffle.Packs.PackEvaluation packs = new Waffle.Packs.PackEvaluation();
            Waffle.Packs.PackTaskSummary task = new Waffle.Packs.PackTaskSummary { Task = "t" };
            foreach (int trial in new int[] { 0, 1, Int32.MaxValue }) task.Trials.Add(new Waffle.Packs.TaskResult { Task = "t", Trial = trial, Reason = new string('r', 3000), SubjectMs = 2, GradingMs = 3 });
            packs.Packs.Add(new Waffle.Packs.PackResult { Id = "p", ContentHash = "sha256:" + new string('a', 500), Tasks = new List<Waffle.Packs.PackTaskSummary> { task } });
            Run run = new Run { TenantId = "ten_a", CaptureContent = true };
            Dictionary<string, string> ids = new Dictionary<string, string> { { packs.Packs[0].ContentHash, "pck_1" } };
            List<TaskResult> rows = Waffle.Server.Core.Results.PackRows.From(run, packs, ids);
            CoreAssert.Equal("1,2," + Int32.MaxValue, String.Join(",", rows.Select(r => r.TrialNumber)), "trials");
            CoreAssert.True(rows.All(r => r.PackId == "pck_1" && r.PackName == "p" && r.PackHash!.Length == 128 && r.Reason!.Length == 2000 && r.DurationMs == 5), "values");
            CoreAssert.True(rows.All(r => r.TrialId == null), "without stored trials there is nothing to name");
            string second = Waffle.Server.Core.Results.ResultIds.Trial(run.Id, "pack:p/t", 2);
            CoreAssert.Equal("," + second + ",", String.Join(",", Waffle.Server.Core.Results.PackRows.From(run, packs, ids, new HashSet<string> { second }).Select(r => r.TrialId)), "only a stored trial is named");
            run.CaptureContent = false;
            CoreAssert.True(Waffle.Server.Core.Results.PackRows.From(run, packs).All(r => r.Reason == null && r.PackId == null), "without content and without known packs");
            return Task.CompletedTask;
        }

        private static async Task PrivateFilesAsync(CancellationToken ct)
        {
            if (OperatingSystem.IsWindows()) return;
            const UnixFileMode others = UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute;
            string folder = Directory.CreateTempSubdirectory("waffle-private-").FullName;
            try
            {
                string data = Path.Combine(folder, "a", "data");
                IDatabase database = DatabaseFactory.Sqlite(Path.Combine(data, "waffle.db"));
                await using (database.ConfigureAwait(false))
                {
                    await database.InitializeAsync(ct).ConfigureAwait(false);
                    ContentStore store = new ContentStore(Path.Combine(data, "content"));
                    await store.WriteAsync("ten_a", "secret", ct).ConfigureAwait(false);
                    CoreAssert.True(Directory.GetFiles(data, "waffle.db*").Length > 1, "the write-ahead log is there too");
                    foreach (string path in Directory.GetFileSystemEntries(Path.Combine(folder, "a"), "*", SearchOption.AllDirectories)) CoreAssert.True((File.GetUnixFileMode(path) & others) == 0, path + " has the mode " + File.GetUnixFileMode(path));
                }
                CoreAssert.Throws<IOException>(() => PrivateFiles.CreateFile(Path.Combine(data, "waffle.db")), "an existing file is never replaced");
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}

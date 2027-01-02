namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Waffle.Runner;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A fake server and an enrolled runner folder with short timings. Agents started here are stopped on disposal.
    /// </summary>
    public sealed class RunnerFixture : IDisposable
    {
        private readonly List<CancellationTokenSource> _Stops = new List<CancellationTokenSource>();
        private readonly List<Task> _Agents = new List<Task>();

        /// <summary>
        /// Server.
        /// </summary>
        public FakeRunnerServer Server { get; } = new FakeRunnerServer();

        /// <summary>
        /// Runner folder.
        /// </summary>
        public string Folder { get; private set; }

        /// <summary>
        /// Log of all agents.
        /// </summary>
        public MemoryRunnerLog Log { get; } = new MemoryRunnerLog();

        /// <summary>
        /// Executor. Null uses the real one.
        /// </summary>
        public ScriptedRunnerExecutor? Executor { get; set; } = new ScriptedRunnerExecutor();

        /// <summary>
        /// Environment variables of the runner.
        /// </summary>
        public Dictionary<string, string> Variables { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Short timings.
        /// </summary>
        public RunnerTimings Timings { get; } = Fast();

        /// <summary>
        /// The agent started last.
        /// </summary>
        public RunnerAgent? Agent { get; private set; } = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        public RunnerFixture()
        {
            Folder = TempFolder();
            Enroll(Folder, "rnr_1");
        }

        /// <summary>
        /// Timings for tests.
        /// </summary>
        /// <returns>Timings.</returns>
        public static RunnerTimings Fast()
        {
            return new RunnerTimings
            {
                HeartbeatInterval = TimeSpan.FromMilliseconds(100),
                DeadLinkTimeout = TimeSpan.FromSeconds(10),
                DropDelay = TimeSpan.FromMilliseconds(30),
                FirstRefusalDelay = TimeSpan.FromMilliseconds(100),
                LongestRefusalDelay = TimeSpan.FromMilliseconds(400),
                BatchInterval = TimeSpan.FromMilliseconds(20),
                CloseTimeout = TimeSpan.FromSeconds(2)
            };
        }

        /// <summary>
        /// A new empty folder.
        /// </summary>
        /// <returns>Path.</returns>
        public static string TempFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-runner-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        /// <summary>
        /// Wait for a condition.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="what">Description for the failure.</param>
        /// <param name="seconds">Longest wait.</param>
        /// <returns>Task.</returns>
        public static async Task UntilAsync(Func<bool> condition, string what, int seconds = 90)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(seconds);
            while (!condition())
            {
                if (DateTime.UtcNow > end) throw new InvalidOperationException("Did not happen within " + seconds + " seconds: " + what);
                await Task.Delay(10).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// An offer for an API subject.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="epoch">Epoch.</param>
        /// <returns>Offer.</returns>
        public static RunnerRunOffer Offer(string runId, long epoch = 1)
        {
            return new RunnerRunOffer
            {
                CorrelationId = "c-" + runId,
                RunId = runId,
                LeaseEpoch = epoch,
                Subject = new RunnerSubject { Access = RunnerAccessEnum.Api, Provider = "openai", Endpoint = "http://127.0.0.1:9/v1", Model = "m", Auth = "none" },
                Settings = new RunnerRunSettings { Seed = 7 }
            };
        }

        /// <summary>
        /// Change the policy.
        /// </summary>
        /// <param name="edit">Edit.</param>
        public void Policy(Action<RunnerPolicy> edit)
        {
            RunnerPolicyStore store = new RunnerPolicyStore(Folder);
            RunnerPolicy policy = store.Load();
            edit(policy);
            store.Save(policy);
        }

        /// <summary>
        /// Write a credential.
        /// </summary>
        /// <param name="folder">Runner folder.</param>
        /// <param name="runnerId">Runner id.</param>
        /// <param name="secret">Credential.</param>
        public void Enroll(string folder, string runnerId, string secret = FakeRunnerServer.Credential)
        {
            new RunnerCredentialStore(folder).Save(new RunnerCredential { Server = Server.Url, RunnerId = runnerId, Name = "test runner", Secret = secret, EnrolledUtc = DateTime.UtcNow });
        }

        /// <summary>
        /// Start an agent.
        /// </summary>
        /// <param name="connected">Whether to wait for its link.</param>
        /// <returns>Task.</returns>
        public async Task StartAsync(bool connected = true)
        {
            int before = Server.Messages.OfType<RunnerHeartbeat>().Count();
            RunnerAgent agent = new RunnerAgent(new RunnerAgentOptions
            {
                Folder = Folder,
                Timings = Timings,
                Executor = Executor,
                Log = Log,
                Environment = n => Variables.TryGetValue(n, out string? v) ? v : null
            });
            Agent = agent;
            CancellationTokenSource stop = new CancellationTokenSource();
            _Stops.Add(stop);
            Task run = Task.Run(async () =>
            {
                using (agent) await agent.RunAsync(stop.Token).ConfigureAwait(false);
            });
            _Agents.Add(run);
            if (connected) await UntilAsync(() => run.IsFaulted || Server.Messages.OfType<RunnerHeartbeat>().Count() > before, "the runner connects").ConfigureAwait(false);
            if (run.IsFaulted) await run.ConfigureAwait(false);
        }

        /// <summary>
        /// The agent started last, until it ends by itself.
        /// </summary>
        public Task Running
        {
            get { return _Agents[_Agents.Count - 1]; }
        }

        /// <summary>
        /// Stop the agent started last, cleanly.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stops[_Stops.Count - 1].Cancel();
            await _Agents[_Agents.Count - 1].WaitAsync(TimeSpan.FromSeconds(60)).ConfigureAwait(false);
        }

        /// <summary>
        /// Leave the folder as a killed process would: later agents use a copy made while the current one was working.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task CrashAsync()
        {
            // Messages that the copy lacks must not arrive: a real process writes each one to disk before it sends it.
            Server.Stop();
            string copy = TempFolder();
            foreach (string folder in Directory.EnumerateDirectories(Folder, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(copy, Path.GetRelativePath(Folder, folder)));
            // The keys of the spool last, because they are written before their messages.
            foreach (string file in Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories).OrderBy(n => Path.GetFileName(n) == "keys" ? 1 : 0).ToList())
            {
                if (file.EndsWith(".lock", StringComparison.Ordinal) || file.EndsWith(".tmp", StringComparison.Ordinal)) continue;
                string target = Path.Combine(copy, Path.GetRelativePath(Folder, file));
                using (FileStream from = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (FileStream to = File.Create(target)) await from.CopyToAsync(to).ConfigureAwait(false);
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(target, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }
            await StopAsync().ConfigureAwait(false);
            Directory.Delete(Folder, true);
            Folder = copy;
            Server.Start();
        }

        /// <summary>
        /// Send to the runner.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <returns>Task.</returns>
        public Task SendAsync(RunnerMessage message)
        {
            if (message is RunnerRunPause pause) Server.Paused.Add(pause.RunId + ":" + pause.LeaseEpoch);
            if (message is RunnerRunResume resume) Server.Paused.Remove(resume.RunId + ":" + resume.LeaseEpoch);
            return Server.Link().SendAsync(message);
        }

        /// <summary>
        /// Wait for a message of a type.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="match">Condition, or null.</param>
        /// <returns>The first match.</returns>
        public async Task<T> ReceivedAsync<T>(Func<T, bool>? match = null) where T : RunnerMessage
        {
            T? found = null;
            await UntilAsync(() => (found = Server.Messages.OfType<T>().FirstOrDefault(m => match == null || match(m))) != null, "a " + typeof(T).Name + " arrives; log: " + String.Join(" | ", Log.Lines.TakeLast(6))).ConfigureAwait(false);
            return found!;
        }

        /// <summary>
        /// Wait for the end of a run.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="epoch">Epoch.</param>
        /// <returns>The end.</returns>
        public async Task<RunnerRunCompleted> EndAsync(string runId, long epoch = 1)
        {
            await UntilAsync(() => Server.End(runId, epoch) != null, "run " + runId + " ends; log: " + String.Join(" | ", Log.Lines.TakeLast(6)), 180).ConfigureAwait(false);
            return Server.End(runId, epoch)!;
        }

        /// <summary>
        /// Check that the runner broke no rule of the protocol.
        /// </summary>
        public void NoViolations()
        {
            CoreAssert.True(Server.Violations.Count == 0, "protocol violations: " + String.Join("; ", Server.Violations));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            foreach (CancellationTokenSource stop in _Stops) stop.Cancel();
            try
            {
                Task.WaitAll(_Agents.ToArray(), TimeSpan.FromSeconds(30));
            }
            catch (AggregateException)
            {
                // The test reported what matters.
            }
            Server.Dispose();
            foreach (CancellationTokenSource stop in _Stops) stop.Dispose();
            try
            {
                Directory.Delete(Folder, true);
            }
            catch (IOException)
            {
                // Left for the system to clean up.
            }
        }
    }
}

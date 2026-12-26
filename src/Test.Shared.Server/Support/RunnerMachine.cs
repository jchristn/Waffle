namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Runner;
    using Waffle.Runner.Agent;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Execution;
    using Waffle.Runner.Policy;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Enums;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Runners;

    /// <summary>
    /// The real runner agent on a folder of its own, enrolled with a test server.
    /// </summary>
    public sealed class RunnerMachine : IAsyncDisposable
    {
        private readonly ServerHost _Host;
        private readonly string _Folder = RunnerFixture.TempFolder();
        private CancellationTokenSource? _Stop = null;
        private RunnerAgent? _Current = null;
        private Task _Agent = Task.CompletedTask;

        /// <summary>
        /// Runner.
        /// </summary>
        public string Id { get; private set; } = "";

        /// <summary>
        /// Name.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Executor, or null for the one that evaluates.
        /// </summary>
        public IRunnerExecutor? Executor { get; init; }

        /// <summary>
        /// Log.
        /// </summary>
        public MemoryRunnerLog Log { get; } = new MemoryRunnerLog();

        /// <summary>
        /// Requests that wait for a place under the limit of the runner.
        /// </summary>
        public int WaitingRequests
        {
            get { return _Current?.WaitingRequests ?? 0; }
        }

        private RunnerMachine(ServerHost host, string name)
        {
            _Host = host;
            Name = name;
        }

        /// <summary>
        /// Enroll a runner and connect it.
        /// </summary>
        /// <param name="host">Server.</param>
        /// <param name="name">Name.</param>
        /// <param name="executor">Executor, or null for the one that evaluates.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <param name="policy">Changes the owner's policy, which allows endpoints on this machine.</param>
        /// <param name="labels">Labels.</param>
        /// <returns>Connected runner.</returns>
        public static async Task<RunnerMachine> StartAsync(ServerHost host, string name, IRunnerExecutor? executor, CancellationToken ct, Action<RunnerPolicy>? policy = null, params string[] labels)
        {
            RunnerMachine ret = new RunnerMachine(host, name) { Executor = executor };
            RunnerCredential credential = await RunnerApiTests.EnrollAsync(host, await RunnerApiTests.TokenAsync(host, name, ct, labels).ConfigureAwait(false), ct).ConfigureAwait(false);
            ret.Id = credential.RunnerId;
            RunnerPolicyStore store = new RunnerPolicyStore(ret._Folder);
            RunnerPolicy rules = store.Load();
            rules.Endpoints = new List<string> { "127.0.0.1" };
            policy?.Invoke(rules);
            store.Save(rules);
            new RunnerCredentialStore(ret._Folder).Save(credential);
            await ret.ConnectAsync(ct).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// Start the agent, also again after it stopped or the server moved.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        /// <param name="wait">Whether to wait until the server knows it.</param>
        /// <returns>Task.</returns>
        public async Task ConnectAsync(CancellationToken ct, bool wait = true)
        {
            RunnerCredentialStore store = new RunnerCredentialStore(_Folder);
            RunnerCredential credential = store.Load()!;
            credential.Server = _Host.Server.BaseUrl;
            store.Save(credential);
            // The server may not have noticed yet that the link before this one is closed.
            RunnerSession? before = _Host.Server.Services.RunnerHub.Find(credential.RunnerId);
            RunnerAgent agent = new RunnerAgent(new RunnerAgentOptions { Folder = _Folder, Timings = RunnerFixture.Fast(), Executor = Executor, Log = Log, Environment = n => null });
            _Current = agent;
            CancellationTokenSource stop = new CancellationTokenSource();
            _Stop = stop;
            _Agent = Task.Run(async () =>
            {
                using (agent) await agent.RunAsync(stop.Token).ConfigureAwait(false);
            }, CancellationToken.None);
            if (!wait) return;
            await RunnerFixture.UntilAsync(() => _Host.Server.Services.RunnerHub.Find(credential.RunnerId) is RunnerSession now && now != before, "the server uses the new link").ConfigureAwait(false);
            await UntilStateAsync(RunnerStateEnum.Online, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Open another link with the credential of this runner, which makes the server close the agent's link.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Link.</returns>
        public async Task<RawRunner> IntrudeAsync(CancellationToken ct)
        {
            // It says that it holds the same runs, so the server does not take them for lost.
            List<RunnerActiveRun> held = (_Current?.GetStatus().Runs ?? new List<RunnerActiveRun>()).ToList();
            return await RawRunner.ConnectAsync(_Host, new RunnerCredentialStore(_Folder).Load()!, ct, held.ToArray()).ConfigureAwait(false);
        }

        /// <summary>
        /// Stop the agent. Unfinished runs stay on its disk.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task DisconnectAsync()
        {
            if (_Stop == null) return;
            await _Stop.CancelAsync().ConfigureAwait(false);
            await _Agent.WaitAsync(TimeSpan.FromSeconds(60)).ConfigureAwait(false);
            _Stop.Dispose();
            _Stop = null;
        }

        /// <summary>
        /// Wait until the runner ends by itself, and return why.
        /// </summary>
        /// <returns>Code of the exception, or null when it ended without one.</returns>
        public async Task<string?> EndedAsync()
        {
            string? code = null;
            try
            {
                await _Agent.WaitAsync(TimeSpan.FromSeconds(60)).ConfigureAwait(false);
            }
            catch (RunnerProtocolException e)
            {
                code = e.Code;
            }
            _Stop?.Dispose();
            _Stop = null;
            return code;
        }

        /// <summary>
        /// Wait until the server shows a state.
        /// </summary>
        /// <param name="state">State.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Runner.</returns>
        public async Task<Runner> UntilStateAsync(RunnerStateEnum state, CancellationToken ct)
        {
            Runner runner = new Runner();
            for (int i = 0; i < 1200; i++)
            {
                runner = (await _Host.Admin.GetAsync("/api/v1/runners/" + Id, ct).ConfigureAwait(false)).Expect(200).As<Runner>();
                if (runner.State == state) return runner;
                await Task.Delay(25, ct).ConfigureAwait(false);
            }
            CoreAssert.Equal(state, runner.State, "state of the runner; log: " + String.Join(" | ", Log.Lines.TakeLast(6)));
            return runner;
        }

        /// <summary>
        /// Stop the runner and lose the finished trials that it kept, as after a full disk or a cleaned folder. Waits until it
        /// has put them aside, because the server knows earlier that the run ended.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task ForgetAsync()
        {
            string kept = Path.Combine(_Folder, "kept");
            await RunnerFixture.UntilAsync(() => Directory.EnumerateDirectories(kept).Any() && _Current!.GetStatus().Runs.Count < 1, "the runner puts the finished trials aside").ConfigureAwait(false);
            await DisconnectAsync().ConfigureAwait(false);
            Directory.Delete(kept, true);
        }

        /// <inheritdoc />
        public async ValueTask DisposeAsync()
        {
            await DisconnectAsync().ConfigureAwait(false);
            try
            {
                Directory.Delete(_Folder, true);
            }
            catch (IOException)
            {
                // Left for the system to clean up.
            }
        }
    }
}

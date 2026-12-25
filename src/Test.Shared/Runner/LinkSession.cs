namespace Test.Shared.Runner
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner;
    using Waffle.Runner.Link;
    using Waffle.Runner.Security;

    /// <summary>
    /// A link that runs against a fake server until disposed.
    /// </summary>
    public sealed class LinkSession : IDisposable
    {
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();

        /// <summary>
        /// Server.
        /// </summary>
        public FakeRunnerServer Server { get; }

        /// <summary>
        /// Handler.
        /// </summary>
        public RecordingLinkHandler Handler { get; } = new RecordingLinkHandler();

        /// <summary>
        /// Log.
        /// </summary>
        public MemoryRunnerLog Log { get; } = new MemoryRunnerLog();

        /// <summary>
        /// Link.
        /// </summary>
        public RunnerLink Link { get; }

        /// <summary>
        /// The running link.
        /// </summary>
        public Task Running { get; }

        /// <summary>
        /// Instantiate and start.
        /// </summary>
        /// <param name="server">Server. Disposed with this object.</param>
        /// <param name="timings">Timings, or null for short ones.</param>
        /// <param name="credential">Credential.</param>
        public LinkSession(FakeRunnerServer server, RunnerTimings? timings = null, string credential = FakeRunnerServer.Credential)
        {
            ArgumentNullException.ThrowIfNull(server);
            Server = server;
            Link = new RunnerLink(new RunnerServerAddress(server.Url, false).Link, credential, timings ?? RunnerFixture.Fast(), Handler, new RunnerSecrets(), Log);
            Running = Task.Run(() => Link.RunAsync(_Stop.Token));
        }

        /// <summary>
        /// Stop the link and wait for its end.
        /// </summary>
        /// <returns>Task.</returns>
        public async Task StopAsync()
        {
            _Stop.Cancel();
            await Running.WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Stop.Cancel();
            Running.Wait(TimeSpan.FromSeconds(30));
            Server.Dispose();
            _Stop.Dispose();
        }
    }
}

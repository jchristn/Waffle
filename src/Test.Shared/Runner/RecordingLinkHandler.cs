namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Link;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A link handler that records what happens.
    /// </summary>
    public sealed class RecordingLinkHandler : IRunnerLinkHandler
    {
        private readonly object _Lock = new object();
        private readonly List<string> _States = new List<string>();
        private readonly List<RunnerMessage> _Received = new List<RunnerMessage>();
        private string? _ActiveRun = null;

        /// <summary>
        /// States with their code.
        /// </summary>
        public List<string> States
        {
            get { lock (_Lock) return _States.ToList(); }
        }

        /// <summary>
        /// Messages from the server.
        /// </summary>
        public List<RunnerMessage> Received
        {
            get { lock (_Lock) return _Received.ToList(); }
        }

        /// <summary>
        /// Called for each message, or null.
        /// </summary>
        public Action<RunnerMessage>? OnMessage { get; set; } = null;

        /// <summary>
        /// Called when a link opens, before anything is sent on it, or null.
        /// </summary>
        public Action? OnConnected { get; set; } = null;

        /// <summary>
        /// Id of a run that heartbeats report as active, or null.
        /// </summary>
        public string? ActiveRun
        {
            get { lock (_Lock) return _ActiveRun; }
            set { lock (_Lock) _ActiveRun = value; }
        }

        /// <inheritdoc />
        public RunnerHandshake BuildHandshake()
        {
            return new RunnerHandshake { RunnerId = "rnr_1", Name = "n", ProtocolVersion = RunnerProtocol.Version, WaffleVersion = "0", Platform = "p", Architecture = "a", SentUtc = DateTime.UtcNow, MaxRuns = 1, MaxConcurrency = 1, HeartbeatIntervalMs = 100 };
        }

        /// <inheritdoc />
        public Task OnConnectedAsync(RunnerHandshakeAck ack, CancellationToken token)
        {
            OnConnected?.Invoke();
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task OnMessageAsync(RunnerMessage message, CancellationToken token)
        {
            lock (_Lock) _Received.Add(message);
            OnMessage?.Invoke(message);
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public RunnerHeartbeat BuildHeartbeat()
        {
            RunnerHeartbeat ret = new RunnerHeartbeat { SentUtc = DateTime.UtcNow };
            string? run = ActiveRun;
            if (run != null) ret.ActiveRuns.Add(new RunnerActiveRun { RunId = run, LeaseEpoch = 1 });
            return ret;
        }

        /// <inheritdoc />
        public string? NextSequenced()
        {
            return null;
        }

        /// <inheritdoc />
        public void OnStateChanged(RunnerLinkStateEnum state, string? code, string? reason)
        {
            lock (_Lock) _States.Add(state + (code == null ? "" : ":" + code));
        }
    }
}

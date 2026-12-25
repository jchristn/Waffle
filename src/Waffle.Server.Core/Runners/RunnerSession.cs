namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Concurrent;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A connected runner.
    /// </summary>
    public sealed class RunnerSession
    {
        private int _Ready = 0;
        private Runner _Runner;

        /// <summary>
        /// Link.
        /// </summary>
        public IRunnerConnection Connection { get; }

        /// <summary>
        /// What the runner said about itself.
        /// </summary>
        public RunnerHandshake Handshake { get; }

        /// <summary>
        /// Stored runner. Never null.
        /// </summary>
        public Runner Runner
        {
            get { return _Runner; }
            set { _Runner = Require.NotNull(value, nameof(Runner)); }
        }

        /// <summary>
        /// Questions that wait for an answer, by correlation id.
        /// </summary>
        internal ConcurrentDictionary<string, TaskCompletionSource<RunnerMessage>> Waiting { get; } = new ConcurrentDictionary<string, TaskCompletionSource<RunnerMessage>>();

        /// <summary>
        /// When the last heartbeat was written to the database.
        /// </summary>
        internal DateTime Noted { get; set; } = Require.Now();

        /// <summary>
        /// Whether the runs in the handshake were compared with the open leases. No run is offered before, because the
        /// handshake cannot know of it and the run would look lost. Default false.
        /// </summary>
        internal bool IsReady
        {
            get { return Volatile.Read(ref _Ready) != 0; }
            set { Volatile.Write(ref _Ready, value ? 1 : 0); }
        }

        /// <summary>
        /// How far the server's clock is ahead of the runner's; negative when it is behind. The smallest value measured, because
        /// the time a message travels only adds to it. Null before the first measurement.
        /// </summary>
        public TimeSpan? ClockDifference { get; private set; } = null;

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="connection">Link.</param>
        /// <param name="handshake">Handshake.</param>
        /// <param name="runner">Stored runner.</param>
        public RunnerSession(IRunnerConnection connection, RunnerHandshake handshake, Runner runner)
        {
            Connection = Require.NotNull(connection, nameof(connection));
            Handshake = Require.NotNull(handshake, nameof(handshake));
            _Runner = Require.NotNull(runner, nameof(runner));
            Measure(handshake.SentUtc);
        }

        /// <summary>
        /// Compare the clocks with a message that has just arrived.
        /// </summary>
        /// <param name="sentUtc">Time at which the runner sent it, by its own clock.</param>
        internal void Measure(DateTime sentUtc)
        {
            TimeSpan found = DateTime.UtcNow - Require.Utc(sentUtc);
            // A clock that was set while the link is open makes the smallest value useless.
            if (ClockDifference == null || found < ClockDifference || found - ClockDifference > TimeSpan.FromMinutes(1)) ClockDifference = found;
        }
    }
}

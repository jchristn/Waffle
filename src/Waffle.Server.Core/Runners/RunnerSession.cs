namespace Waffle.Server.Core.Runners
{
    using System;
    using System.Collections.Concurrent;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Models;

    /// <summary>
    /// A connected runner.
    /// </summary>
    public sealed class RunnerSession
    {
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
        }
    }
}

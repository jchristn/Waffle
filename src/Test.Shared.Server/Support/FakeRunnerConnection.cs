namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Concurrent;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core.Runners;

    /// <summary>
    /// A link to a runner without a socket, so that a test decides what happens between two steps of the hub.
    /// </summary>
    public sealed class FakeRunnerConnection : IRunnerConnection
    {
        private readonly Func<RunnerMessage, Task> _OnSend;

        /// <summary>
        /// Messages the hub sent.
        /// </summary>
        public ConcurrentQueue<RunnerMessage> Sent { get; } = new ConcurrentQueue<RunnerMessage>();

        /// <summary>
        /// Codes the link was closed with.
        /// </summary>
        public ConcurrentQueue<int> Closed { get; } = new ConcurrentQueue<int>();

        /// <summary>
        /// Whether messages arrive. False makes sending fail as on a link that is gone. Default true.
        /// </summary>
        public Func<RunnerMessage, bool> Arrives { get; init; } = m => true;

        /// <summary>
        /// Whether the link says that it is open. Default true.
        /// </summary>
        public bool IsOpen { get; set; } = true;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="onSend">Called after each message, or null.</param>
        public FakeRunnerConnection(Func<RunnerMessage, Task>? onSend = null)
        {
            _OnSend = onSend ?? (m => Task.CompletedTask);
        }

        /// <inheritdoc />
        public async Task<bool> SendAsync(RunnerMessage message, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(message);
            token.ThrowIfCancellationRequested();
            Sent.Enqueue(message);
            await _OnSend(message).ConfigureAwait(false);
            return Arrives(message);
        }

        /// <inheritdoc />
        public Task CloseAsync(int code, string reason)
        {
            ArgumentNullException.ThrowIfNull(reason);
            Closed.Enqueue(code);
            return Task.CompletedTask;
        }
    }
}

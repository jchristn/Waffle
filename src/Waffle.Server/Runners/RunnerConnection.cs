namespace Waffle.Server.Runners
{
    using System;
    using System.IO;
    using System.Net.WebSockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Runners;
    using WatsonWebserver.Core.WebSockets;

    /// <summary>
    /// The link to a runner over a WebSocket.
    /// </summary>
    internal sealed class RunnerConnection : IRunnerConnection, IDisposable
    {
        private readonly WebSocketSession _Session;
        private readonly SemaphoreSlim _Writing = new SemaphoreSlim(1, 1);
        private readonly CancellationTokenSource _Closed = new CancellationTokenSource();

        /// <summary>
        /// Cancelled when the link was closed from this side.
        /// </summary>
        internal CancellationToken Closed { get; }

        /// <inheritdoc />
        public bool IsOpen
        {
            get { return !Closed.IsCancellationRequested && _Session.IsConnected; }
        }

        internal RunnerConnection(WebSocketSession session)
        {
            _Session = Require.NotNull(session, nameof(session));
            Closed = _Closed.Token;
        }

        /// <inheritdoc />
        public async Task<bool> SendAsync(RunnerMessage message, CancellationToken token = default)
        {
            string text = RunnerProtocol.Serialize(Require.NotNull(message, nameof(message)));
            // A client that stops reading must not hold up a run.
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token, Closed);
            limit.CancelAfter(TimeSpan.FromSeconds(30));
            try
            {
                await _Writing.WaitAsync(limit.Token).ConfigureAwait(false);
                try
                {
                    await _Session.SendTextAsync(text, limit.Token).ConfigureAwait(false);
                    return true;
                }
                finally
                {
                    _Writing.Release();
                }
            }
            catch (Exception e) when (IsGone(e) && !token.IsCancellationRequested)
            {
                return false;
            }
        }

        /// <inheritdoc />
        public async Task CloseAsync(int code, string reason)
        {
            Require.Range(code, 1000, 4999, nameof(code));
            Require.NotBlank(reason, nameof(reason));
            try
            {
                using CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await _Session.CloseAsync((WebSocketCloseStatus)code, reason, limit.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (IsGone(e))
            {
                // It was closed already.
            }
            try
            {
                await _Closed.CancelAsync().ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                // The link ended at the same moment.
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Closed.Dispose();
        }

        /// <summary>
        /// Whether an error only says that the other side is gone.
        /// </summary>
        /// <param name="exception">Error.</param>
        /// <returns>True when it does.</returns>
        internal static bool IsGone(Exception exception)
        {
            return exception is WebSocketException || exception is IOException || exception is ObjectDisposedException || exception is OperationCanceledException || exception is InvalidOperationException;
        }
    }
}

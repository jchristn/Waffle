namespace Waffle.Server.Runners
{
    using System;
    using System.Net.WebSockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Runners;
    using Waffle.Server.Core.Security;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.WebSockets;

    /// <summary>
    /// Accepts the links of runners: handshake first, then messages in the order they came.
    /// </summary>
    internal sealed class RunnerSocket
    {
        private const string _Scheme = "Bearer ";
        private readonly ServerServices _Services;
        private readonly string _Version;
        private readonly CancellationToken _Stopping;
        private int _Active = 0;

        /// <summary>
        /// Open links.
        /// </summary>
        internal int Active
        {
            get { return Volatile.Read(ref _Active); }
        }

        internal RunnerSocket(ServerServices services, string version, CancellationToken stopping)
        {
            _Services = Require.NotNull(services, nameof(services));
            _Version = Require.NotBlank(version, nameof(version));
            _Stopping = stopping;
        }

        /// <summary>
        /// Serve one link until it ends.
        /// </summary>
        /// <param name="http">Upgrade request.</param>
        /// <param name="socket">Socket.</param>
        /// <returns>Task.</returns>
        internal async Task HandleAsync(HttpContextBase http, WebSocketSession socket)
        {
            Require.NotNull(http, nameof(http));
            Require.NotNull(socket, nameof(socket));
            Interlocked.Increment(ref _Active);
            using RunnerConnection connection = new RunnerConnection(socket);
            using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(_Stopping, connection.Closed);
            RunnerSession? session = null;
            try
            {
                string? header = http.Request.RetrieveHeaderValue("authorization");
                string? credential = header != null && header.StartsWith(_Scheme, StringComparison.OrdinalIgnoreCase) ? header.Substring(_Scheme.Length).Trim() : null;
                RunnerHandshake? handshake = await ReadHandshakeAsync(socket, connection, source.Token).ConfigureAwait(false);
                if (handshake == null) return;
                session = await _Services.RunnerHub.ConnectAsync(connection, handshake, credential, _Version, source.Token).ConfigureAwait(false);
                if (session == null)
                {
                    _Services.Logging.Debug("[Runners] a link from " + LogText.Word(http.Request.Source.IpAddress) + " is refused: runner=" + LogText.Word(handshake.RunnerId));
                    await connection.CloseAsync((int)WebSocketCloseStatus.PolicyViolation, "handshake refused").ConfigureAwait(false);
                    return;
                }
                Task checking = CheckAsync(session, source.Token);
                try
                {
                    await ReadAsync(socket, connection, session, source.Token).ConfigureAwait(false);
                }
                finally
                {
                    await source.CancelAsync().ConfigureAwait(false);
                    await checking.ConfigureAwait(false);
                }
            }
            catch (Exception e) when (RunnerConnection.IsGone(e))
            {
                if (_Stopping.IsCancellationRequested) await connection.CloseAsync((int)WebSocketCloseStatus.EndpointUnavailable, "server is stopping").ConfigureAwait(false);
                else _Services.Logging.Debug("[Runners] a link ended: " + e.Message);
            }
            catch (ServerException e)
            {
                // The database is away or a message could not be stored. It was not acknowledged, so the runner sends it again.
                _Services.Logging.Warn("[Runners] a link is closed: " + e.Message);
                await connection.CloseAsync((int)WebSocketCloseStatus.EndpointUnavailable, "try again later").ConfigureAwait(false);
            }
            finally
            {
                try
                {
                    if (session != null) await _Services.RunnerHub.DisconnectAsync(session).ConfigureAwait(false);
                }
                catch (ServerException e)
                {
                    _Services.Logging.Warn("[Runners] the end of a link could not be stored: " + e.Message);
                }
                Interlocked.Decrement(ref _Active);
            }
        }

        private static void Observe(Task task)
        {
            task.ContinueWith(t => t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }

        private static async Task RejectAsync(RunnerConnection connection, string code, string message, CancellationToken token)
        {
            await connection.SendAsync(new RunnerErrorMessage { Code = code, Message = message.Length > 1000 ? message.Substring(0, 1000) : message }, token).ConfigureAwait(false);
        }

        private async Task<RunnerHandshake?> ReadHandshakeAsync(WebSocketSession socket, RunnerConnection connection, CancellationToken token)
        {
            Task<WebSocketMessage> receiving = socket.ReceiveAsync(token);
            // A socket whose receive is cancelled is aborted and could not send a close code, so the time runs beside it.
            if (await Task.WhenAny(receiving, Task.Delay(_Services.RunnerHub.Times.Handshake, token)).ConfigureAwait(false) != receiving && !token.IsCancellationRequested)
            {
                await connection.CloseAsync(RunnerProtocol.CloseHandshakeTimeout, "no handshake in time").ConfigureAwait(false);
                Observe(receiving);
                return null;
            }
            try
            {
                WebSocketMessage? first = await receiving.ConfigureAwait(false);
                if (first == null) return null;
                if (first.MessageType == WebSocketMessageType.Text && RunnerProtocol.Deserialize(first.Text) is RunnerHandshake handshake) return handshake;
                await RejectAsync(connection, RunnerErrorCodes.HandshakeRequired, "The first message must be a handshake.", token).ConfigureAwait(false);
            }
            catch (RunnerProtocolException e)
            {
                await RejectAsync(connection, e.Code, e.Message, token).ConfigureAwait(false);
            }
            await connection.CloseAsync((int)WebSocketCloseStatus.PolicyViolation, "handshake required").ConfigureAwait(false);
            return null;
        }

        private async Task ReadAsync(WebSocketSession socket, RunnerConnection connection, RunnerSession session, CancellationToken token)
        {
            while (true)
            {
                WebSocketMessage? message = await socket.ReceiveAsync(token).ConfigureAwait(false);
                if (message == null) return;
                RunnerMessage parsed;
                try
                {
                    if (message.MessageType != WebSocketMessageType.Text) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "Messages are text.");
                    parsed = RunnerProtocol.Deserialize(message.Text);
                }
                catch (RunnerProtocolException e)
                {
                    await RejectAsync(connection, e.Code, e.Message, token).ConfigureAwait(false);
                    continue;
                }
                await _Services.RunnerHub.ReceiveAsync(session, parsed, token).ConfigureAwait(false);
            }
        }

        private async Task CheckAsync(RunnerSession session, CancellationToken token)
        {
            try
            {
                while (true)
                {
                    await Task.Delay(_Services.RunnerHub.Times.Recheck, token).ConfigureAwait(false);
                    try
                    {
                        if (await _Services.RunnerHub.IsValidAsync(session, token).ConfigureAwait(false)) continue;
                    }
                    catch (ServerException e)
                    {
                        _Services.Logging.Warn("[Runners] a credential could not be checked: " + e.Message);
                        continue;
                    }
                    await _Services.RunnerHub.RevokeAsync(session.Runner.Id).ConfigureAwait(false);
                    return;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // The link ended.
            }
        }
    }
}

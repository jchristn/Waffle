namespace Waffle.Server.Events
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net.WebSockets;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Events;
    using Waffle.Server.Core.Security;
    using Waffle.Server.Core.Services;
    using Waffle.Server.Http;
    using WatsonWebserver.Core;
    using WatsonWebserver.Core.WebSockets;

    /// <summary>
    /// Serves event clients. The contract describes the messages.
    /// </summary>
    internal sealed class EventSocket
    {
        /// <summary>
        /// Path of the socket.
        /// </summary>
        internal const string Path = "/api/v1/events";

        private const int _NotAuthenticated = 4401;
        private const int _OriginRefused = 4403;
        private const int _TooSlow = 4408;
        private const int _MaxFilter = 100;
        private readonly ServerServices _Services;
        private readonly ServerOptions _Options;
        private readonly Func<HttpContextBase, RequestInfo> _Info;
        private readonly CancellationToken _Stopping;
        private int _Active = 0;

        /// <summary>
        /// Clients connected now.
        /// </summary>
        internal int Active
        {
            get { return Volatile.Read(ref _Active); }
        }

        internal EventSocket(ServerServices services, ServerOptions options, Func<HttpContextBase, RequestInfo> info, CancellationToken stopping)
        {
            _Services = Require.NotNull(services, nameof(services));
            _Options = Require.NotNull(options, nameof(options));
            _Info = Require.NotNull(info, nameof(info));
            _Stopping = stopping;
        }

        internal async Task HandleAsync(HttpContextBase http, WebSocketSession session)
        {
            Require.NotNull(http, nameof(http));
            Require.NotNull(session, nameof(session));
            using CancellationTokenSource source = CancellationTokenSource.CreateLinkedTokenSource(_Stopping);
            Interlocked.Increment(ref _Active);
            try
            {
                string? origin = http.Request.RetrieveHeaderValue("origin");
                if (!String.IsNullOrEmpty(origin) && !ApiDispatcher.IsSameHost(origin, http) && !_Services.IsOriginAllowed(origin))
                {
                    _Services.Logging.Debug("[Events] a link from " + LogText.Word(_Info(http).SourceIp) + " is refused: its origin is not allowed, request=" + LogText.Word(_Info(http).RequestId));
                    await CloseAsync(session, _OriginRefused, "origin not allowed").ConfigureAwait(false);
                    return;
                }
                RequestInfo info = _Info(http);
                Caller? caller = await SignInAsync(http, session, info, source.Token).ConfigureAwait(false);
                if (caller == null) return;
                await ServeAsync(session, caller, source).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (_Stopping.IsCancellationRequested)
            {
                await CloseAsync(session, (int)WebSocketCloseStatus.EndpointUnavailable, "server is stopping").ConfigureAwait(false);
            }
            catch (Exception e) when (e is WebSocketException || e is IOException || e is ObjectDisposedException || e is OperationCanceledException || e is InvalidOperationException)
            {
                // The client is gone.
                _Services.Logging.Debug("[Events] client left: " + e.Message);
            }
            finally
            {
                Interlocked.Decrement(ref _Active);
            }
        }

        private static async Task CloseAsync(WebSocketSession session, int code, string reason)
        {
            try
            {
                using CancellationTokenSource limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await session.CloseAsync((WebSocketCloseStatus)code, reason, limit.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is WebSocketException || e is IOException || e is ObjectDisposedException || e is OperationCanceledException || e is InvalidOperationException)
            {
                // It was closed already.
            }
        }

        private static ClientMessage Parse(WebSocketMessage message)
        {
            if (message.MessageType != WebSocketMessageType.Text) throw new ServerException(ErrorCodes.InvalidJson, "Send text with a JSON object.");
            return RequestReader.Read<ClientMessage>(Encoding.UTF8.GetBytes(message.Text));
        }

        private static Task SendAsync(WebSocketSession session, SemaphoreSlim writing, object message, CancellationToken token)
        {
            return SendTextAsync(session, writing, JsonSerializer.Serialize(message, message.GetType(), ServerJson.Options), token);
        }

        private static async Task SendTextAsync(WebSocketSession session, SemaphoreSlim writing, string text, CancellationToken token)
        {
            await writing.WaitAsync(token).ConfigureAwait(false);
            try
            {
                await session.SendTextAsync(text, token).ConfigureAwait(false);
            }
            finally
            {
                writing.Release();
            }
        }

        private static Dictionary<string, object?> Message(string type)
        {
            return new Dictionary<string, object?> { { "type", type } };
        }

        private static Dictionary<string, object?> Error(string code, string message)
        {
            Dictionary<string, object?> ret = Message("error");
            ret["code"] = code;
            ret["message"] = message;
            return ret;
        }

        private async Task<Caller?> SignInAsync(HttpContextBase http, WebSocketSession session, RequestInfo info, CancellationToken token)
        {
            using SemaphoreSlim writing = new SemaphoreSlim(1, 1);
            Caller? ret = await _Services.Auth.AuthenticateAsync(http.Request.RetrieveHeaderValue, info, token).ConfigureAwait(false);
            if (ret != null) return ret;
            // The wait is not cancelled by a token, because cancelling a read would abort the socket before its close code is sent.
            Task<WebSocketMessage?> receive = session.ReceiveAsync(CancellationToken.None)!;
            if (await Task.WhenAny(receive, Task.Delay(TimeSpan.FromSeconds(_Options.AuthenticationSeconds), token)).ConfigureAwait(false) != receive)
            {
                token.ThrowIfCancellationRequested();
                await CloseAsync(session, _TooSlow, "no authentication in time").ConfigureAwait(false);
                Observe(receive);
                return null;
            }
            WebSocketMessage? first = await receive.ConfigureAwait(false);
            if (first == null) return null;
            ClientMessage? message = null;
            try
            {
                message = Parse(first);
            }
            catch (ServerException)
            {
                // Anything but the right message is no sign-in.
            }
            if (message?.Type == "authenticate" && !String.IsNullOrEmpty(message.Token))
            {
                string bearer = "Bearer " + message.Token;
                ret = await _Services.Auth.AuthenticateAsync(name => String.Equals(name, "authorization", StringComparison.OrdinalIgnoreCase) ? bearer : null, info, token).ConfigureAwait(false);
            }
            if (ret != null) return ret;
            _Services.Logging.Debug("[Events] a link from " + LogText.Word(info.SourceIp) + " is refused: " + ErrorCodes.NotAuthenticated + ", request=" + LogText.Word(info.RequestId));
            await SendAsync(session, writing, Error(ErrorCodes.NotAuthenticated, "Send `authenticate` with a valid token first."), token).ConfigureAwait(false);
            await CloseAsync(session, _NotAuthenticated, "not authenticated").ConfigureAwait(false);
            return null;
        }

        private static void Observe(Task task)
        {
            task.ContinueWith(t => t.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private async Task ServeAsync(WebSocketSession session, Caller caller, CancellationTokenSource source)
        {
            using SemaphoreSlim writing = new SemaphoreSlim(1, 1);
            using EventSubscription subscription = _Services.Events.Subscribe(caller.Scope.TenantId, caller.User.Role);
            Dictionary<string, object?> welcome = Message("welcome");
            welcome["instanceId"] = _Services.Events.InstanceId;
            welcome["sequence"] = _Services.Events.Sequence;
            welcome["heartbeatSeconds"] = _Options.HeartbeatSeconds;
            welcome["tenantId"] = caller.Tenant.Id;
            welcome["role"] = caller.User.Role;
            await SendAsync(session, writing, welcome, source.Token).ConfigureAwait(false);

            Task reading = ReadAsync(session, subscription, writing, source.Token);
            Task sending = ForwardAsync(session, subscription, writing, source.Token);
            Task beating = BeatAsync(session, writing, source.Token);
            Task checking = CheckAsync(caller, source.Token);
            Task first = await Task.WhenAny(reading, sending, beating, checking).ConfigureAwait(false);
            if (_Stopping.IsCancellationRequested || (first == sending && _Services.IsStopping)) await CloseAsync(session, (int)WebSocketCloseStatus.EndpointUnavailable, "server is stopping").ConfigureAwait(false);
            else if (first == checking && checking.IsCompletedSuccessfully)
            {
                await SendAsync(session, writing, Error(ErrorCodes.NotAuthenticated, "The session or credential is no longer valid."), source.Token).ConfigureAwait(false);
                await CloseAsync(session, _NotAuthenticated, "no longer authenticated").ConfigureAwait(false);
            }
            else await CloseAsync(session, (int)WebSocketCloseStatus.NormalClosure, "bye").ConfigureAwait(false);
            await source.CancelAsync().ConfigureAwait(false);
            foreach (Task task in new Task[] { reading, sending, beating, checking }) Observe(task);
            await Task.WhenAny(Task.WhenAll(sending, beating, checking), Task.Delay(1000)).ConfigureAwait(false);
        }

        private async Task ReadAsync(WebSocketSession session, EventSubscription subscription, SemaphoreSlim writing, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                WebSocketMessage? received = await session.ReceiveAsync(CancellationToken.None).ConfigureAwait(false);
                if (received == null) return;
                ClientMessage message;
                try
                {
                    message = Parse(received);
                }
                catch (ServerException e)
                {
                    await SendAsync(session, writing, Error(e.Code, e.Message), token).ConfigureAwait(false);
                    continue;
                }
                if (message.Type == "ping") await SendAsync(session, writing, Message("pong"), token).ConfigureAwait(false);
                else if (message.Type == "subscribe") await SubscribeAsync(session, subscription, writing, message, token).ConfigureAwait(false);
                else await SendAsync(session, writing, Error(ErrorCodes.ValidationFailed, "`type` must be `subscribe` or `ping`."), token).ConfigureAwait(false);
            }
        }

        private async Task SubscribeAsync(WebSocketSession session, EventSubscription subscription, SemaphoreSlim writing, ClientMessage message, CancellationToken token)
        {
            if (message.RunIds.Count > _MaxFilter || message.Types.Count > _MaxFilter || message.RunIds.Contains(null!) || message.Types.Contains(null!))
            {
                await SendAsync(session, writing, Error(ErrorCodes.ValidationFailed, "`runIds` and `types` may each have at most 100 entries."), token).ConfigureAwait(false);
                return;
            }
            // Nothing else is sent between the answer and the events that it announces.
            await writing.WaitAsync(token).ConfigureAwait(false);
            try
            {
                long sequence = _Services.Events.Sequence;
                bool kept = _Services.Events.Configure(subscription, message.RunIds, message.Types, message.AfterSequence, message.InstanceId);
                Dictionary<string, object?> answer = Message("subscribed");
                answer["sequence"] = message.AfterSequence != null && kept ? message.AfterSequence.Value : sequence;
                await session.SendTextAsync(ServerJson.Serialize(answer), token).ConfigureAwait(false);
                if (kept) return;
                Dictionary<string, object?> resync = Message("resync");
                resync["sequence"] = sequence;
                await session.SendTextAsync(ServerJson.Serialize(resync), token).ConfigureAwait(false);
            }
            finally
            {
                writing.Release();
            }
        }

        private async Task ForwardAsync(WebSocketSession session, EventSubscription subscription, SemaphoreSlim writing, CancellationToken token)
        {
            await foreach (ServerEvent item in subscription.Reader.ReadAllAsync(token).ConfigureAwait(false))
            {
                Dictionary<string, object?> message = Message(item.Type);
                message["sequence"] = item.Sequence;
                message["timestampUtc"] = item.TimestampUtc;
                message["tenantId"] = item.TenantId;
                message["runId"] = item.RunId;
                message["data"] = item.Data;
                await SendAsync(session, writing, message, token).ConfigureAwait(false);
                // The last event. The caller closes the socket.
                if (item.Type == "server.stopping") return;
                if (subscription.Reader.Count > 0 || !subscription.TakeLost()) continue;
                Dictionary<string, object?> resync = Message("resync");
                resync["sequence"] = _Services.Events.Sequence;
                await SendAsync(session, writing, resync, token).ConfigureAwait(false);
            }
        }

        private async Task BeatAsync(WebSocketSession session, SemaphoreSlim writing, CancellationToken token)
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(_Options.HeartbeatSeconds), token).ConfigureAwait(false);
                Dictionary<string, object?> beat = Message("heartbeat");
                beat["sequence"] = _Services.Events.Sequence;
                await SendAsync(session, writing, beat, token).ConfigureAwait(false);
            }
        }

        private async Task CheckAsync(Caller caller, CancellationToken token)
        {
            while (true)
            {
                await Task.Delay(TimeSpan.FromSeconds(_Options.RecheckSeconds), token).ConfigureAwait(false);
                Caller? now = await _Services.Auth.RecheckAsync(caller, token).ConfigureAwait(false);
                // A changed role would need another filter, so the client signs in again.
                if (now == null || now.User.Role != caller.User.Role) return;
            }
        }
    }
}

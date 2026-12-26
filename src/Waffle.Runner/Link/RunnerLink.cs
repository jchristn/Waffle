namespace Waffle.Runner.Link
{
    using System;
    using System.Buffers;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.WebSockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Channels;
    using System.Threading.Tasks;
    using Waffle.Runner.Logging;
    using Waffle.Runner.Protocol;
    using Waffle.Runner.Security;

    /// <summary>
    /// Keeps a WebSocket to the server open: connects, shakes hands, sends heartbeats and messages, and connects again after
    /// a drop or refusal. Thread safe; RunAsync runs once at a time.
    /// </summary>
    public class RunnerLink
    {
        private const int _MaxUnreadable = 10;
        private const int _MaxControl = 1000;
        private readonly Uri _Address;
        private readonly string _Credential;
        private readonly RunnerTimings _Timings;
        private readonly IRunnerLinkHandler _Handler;
        private readonly RunnerSecrets _Secrets;
        private readonly IRunnerLog _Log;
        private readonly object _Lock = new object();
        private readonly object _HeartbeatLock = new object();
        private Channel<RunnerMessage>? _Control = null;
        private SemaphoreSlim? _Wake = null;
        private CancellationTokenSource? _Session = null;
        private string? _RestartReason = null;
        private long _Opened = 0;
        private long _HeartbeatSequence = 0;
        private long _HeartbeatSentAt = 0;
        private long _LastAnswerAt = 0;
        private double? _RoundTripMs = null;

        /// <summary>
        /// Links opened since the start, less one.
        /// </summary>
        public int Reconnects
        {
            get { return (int)Math.Clamp(Interlocked.Read(ref _Opened) - 1, 0, Int32.MaxValue); }
        }

        /// <summary>
        /// Time that the last answered heartbeat took, or null.
        /// </summary>
        public double? RoundTripMs
        {
            get { lock (_HeartbeatLock) return _RoundTripMs; }
        }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="address">Address of the link (ws or wss). Not null.</param>
        /// <param name="credential">Credential.</param>
        /// <param name="timings">Timings. Not null.</param>
        /// <param name="handler">Handler. Not null.</param>
        /// <param name="secrets">Known secrets, removed from everything sent. Not null.</param>
        /// <param name="log">Log. Not null.</param>
        /// <exception cref="ArgumentException">An argument is null or not valid.</exception>
        public RunnerLink(Uri address, string credential, RunnerTimings timings, IRunnerLinkHandler handler, RunnerSecrets secrets, IRunnerLog log)
        {
            ArgumentNullException.ThrowIfNull(credential);
            ArgumentNullException.ThrowIfNull(timings);
            ArgumentNullException.ThrowIfNull(handler);
            ArgumentNullException.ThrowIfNull(secrets);
            ArgumentNullException.ThrowIfNull(log);
            _Address = RunnerGuard.NotNull(address, nameof(address));
            if (!address.IsAbsoluteUri || address.Scheme != "ws" && address.Scheme != "wss") throw new ArgumentException("The address must be an absolute ws or wss URL.", nameof(address));
            _Credential = RunnerGuard.Credential(credential, nameof(credential));
            _Timings = RunnerGuard.NotNull(timings, nameof(timings));
            _Handler = RunnerGuard.NotNull(handler, nameof(handler));
            _Secrets = RunnerGuard.NotNull(secrets, nameof(secrets));
            _Log = RunnerGuard.NotNull(log, nameof(log));
            _Secrets.Add(credential);
        }

        /// <summary>
        /// Keep the link open until cancelled.
        /// </summary>
        /// <param name="token">Cancellation token. Closes the link cleanly.</param>
        /// <returns>Task that ends after the link closed.</returns>
        public async Task RunAsync(CancellationToken token)
        {
            RunnerReconnectPolicy policy = new RunnerReconnectPolicy(_Timings);
            try
            {
                while (!token.IsCancellationRequested)
                {
                    _Handler.OnStateChanged(RunnerLinkStateEnum.Connecting, null, null);
                    RunnerLinkEnd end = await SessionAsync(policy, token).ConfigureAwait(false);
                    if (token.IsCancellationRequested) break;
                    TimeSpan delay = end.Refused ? policy.AfterRefusal() : policy.AfterDrop();
                    _Log.Write(end.Refused ? RunnerLogLevelEnum.Warning : RunnerLogLevelEnum.Info, end.Reason + " Trying again in " + delay.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture) + " seconds.");
                    _Handler.OnStateChanged(end.Refused ? RunnerLinkStateEnum.Refused : RunnerLinkStateEnum.Offline, end.Code, end.Reason);
                    await Task.Delay(delay, token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                // Asked to stop.
            }
            finally
            {
                _Handler.OnStateChanged(RunnerLinkStateEnum.Stopped, null, null);
            }
        }

        /// <summary>
        /// Send a message that is not sequenced. It is dropped when no link is open, or when 1000 wait because the link is
        /// stuck: the other side asks again, or no longer needs it.
        /// </summary>
        /// <param name="message">Message. Not null.</param>
        /// <returns>Whether a link took it.</returns>
        /// <exception cref="ArgumentNullException">Message is null.</exception>
        public bool Post(RunnerMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            Channel<RunnerMessage>? control;
            lock (_Lock) control = _Control;
            if (control == null || !control.Writer.TryWrite(message)) return false;
            Wake();
            return true;
        }

        /// <summary>
        /// Say that a sequenced message may be waiting.
        /// </summary>
        public void Wake()
        {
            lock (_Lock)
            {
                if (_Wake != null && _Wake.CurrentCount < 1) _Wake.Release();
            }
        }

        /// <summary>
        /// Close the current link and open a new one after the wait for a drop. Has no effect without a link.
        /// </summary>
        /// <param name="reason">Reason, for the log. Not empty.</param>
        public void Restart(string reason)
        {
            RunnerGuard.Text(reason, 1024, nameof(reason));
            lock (_Lock)
            {
                if (_Session == null) return;
                _RestartReason = reason;
                _Session.Cancel();
            }
        }

        private static RunnerLinkEnd Dropped(string reason)
        {
            return new RunnerLinkEnd(false, null, reason);
        }

        private static RunnerLinkEnd Refusal(string code, string reason)
        {
            return new RunnerLinkEnd(true, code, reason);
        }

        private static RunnerLinkEnd Closed(WebSocketCloseStatus? status, string? description)
        {
            int code = (int)(status ?? WebSocketCloseStatus.NormalClosure);
            string why = String.IsNullOrWhiteSpace(description) ? "" : ": " + description;
            switch (code)
            {
                case RunnerProtocol.CloseCredentialRevoked: return Refusal(RunnerErrorCodes.CredentialRevoked, "The server revoked the credential" + why + ".");
                case RunnerProtocol.CloseHandshakeTimeout: return Refusal(RunnerErrorCodes.HandshakeTimeout, "The server got no handshake in time.");
                case RunnerProtocol.CloseReplaced: return Refusal(RunnerErrorCodes.CredentialInvalid, "Another process uses the credential of this runner.");
                case (int)WebSocketCloseStatus.ProtocolError:
                case (int)WebSocketCloseStatus.PolicyViolation:
                case (int)WebSocketCloseStatus.MessageTooBig:
                    return Refusal(RunnerErrorCodes.InvalidMessage, "The server closed the link with status " + code.ToString(CultureInfo.InvariantCulture) + why + ".");
                default: return Dropped("The server closed the link" + why + ".");
            }
        }

        private static async Task QuietAsync(Task task)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is WebSocketException || ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                // The link is ending; the first failure was reported.
            }
        }

        private async Task<RunnerLinkEnd> SessionAsync(RunnerReconnectPolicy policy, CancellationToken token)
        {
            using (ClientWebSocket socket = new ClientWebSocket())
            using (CancellationTokenSource abort = new CancellationTokenSource())
            {
                socket.Options.SetRequestHeader("Authorization", "Bearer " + _Credential);
                socket.Options.CollectHttpResponseDetails = true;
                RunnerLinkEnd? failed = await ConnectAsync(socket, token).ConfigureAwait(false);
                if (failed != null) return failed;

                RunnerHandshakeAck ack;
                try
                {
                    using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        limit.CancelAfter(_Timings.HandshakeTimeout);
                        RunnerHandshake handshake = _Handler.BuildHandshake();
                        // This link counts only once it is accepted, so every link before it was a connection.
                        handshake.Reconnects = (int)Math.Min(Interlocked.Read(ref _Opened), Int32.MaxValue);
                        await SendAsync(socket, _Secrets.ScrubMessage(RunnerProtocol.Serialize(handshake)), limit.Token).ConfigureAwait(false);
                        RunnerFrame frame = await ReceiveAsync(socket, limit.Token).ConfigureAwait(false);
                        if (frame.End != null) return await CloseAsync(socket, frame.End).ConfigureAwait(false);
                        RunnerHandshakeAck? answer = frame.Unreadable ? null : RunnerProtocol.Deserialize(frame.Text) as RunnerHandshakeAck;
                        if (answer == null) return await CloseAsync(socket, Refusal(RunnerErrorCodes.HandshakeRequired, "The server sent something else before the answer to the handshake.")).ConfigureAwait(false);
                        ack = answer;
                    }
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    return Dropped("The server did not answer the handshake in time.");
                }
                catch (OperationCanceledException)
                {
                    return Dropped("Stopped.");
                }
                catch (ArgumentException ex)
                {
                    return await CloseAsync(socket, Refusal(RunnerErrorCodes.InvalidConfiguration, "The handshake could not be made: " + ex.Message)).ConfigureAwait(false);
                }
                catch (RunnerProtocolException ex)
                {
                    return await CloseAsync(socket, Refusal(ex.Code, "The answer to the handshake cannot be read: " + ex.Message)).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is WebSocketException || ex is IOException)
                {
                    return Dropped("The link failed during the handshake: " + ex.Message);
                }

                if (!ack.Accepted) return await CloseAsync(socket, Refusal(ack.Code ?? RunnerErrorCodes.InternalError, "The server refused the link: " + (ack.Reason ?? ack.Code) + ".")).ConfigureAwait(false);
                if (!RunnerProtocol.IsCompatible(RunnerProtocol.Version, ack.ProtocolVersion))
                    return await CloseAsync(socket, Refusal(RunnerErrorCodes.VersionMismatch, "The server uses runner protocol " + ack.ProtocolVersion + " and this runner uses " + RunnerProtocol.Version + ". Update the older one.")).ConfigureAwait(false);

                policy.Opened();
                Interlocked.Increment(ref _Opened);
                return await OpenAsync(socket, ack, abort, token).ConfigureAwait(false);
            }
        }

        private async Task<RunnerLinkEnd> OpenAsync(ClientWebSocket socket, RunnerHandshakeAck ack, CancellationTokenSource abort, CancellationToken token)
        {
            using (CancellationTokenSource session = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (SemaphoreSlim wake = new SemaphoreSlim(1, Int32.MaxValue))
            {
                Channel<RunnerMessage> control = Channel.CreateBounded<RunnerMessage>(new BoundedChannelOptions(_MaxControl) { FullMode = BoundedChannelFullMode.Wait });
                lock (_Lock)
                {
                    _Control = control;
                    _Wake = wake;
                    _Session = session;
                    _RestartReason = null;
                }
                lock (_HeartbeatLock)
                {
                    _HeartbeatSequence = 0;
                    _RoundTripMs = null;
                    _LastAnswerAt = Stopwatch.GetTimestamp();
                }
                RunnerLinkEnd end;
                Task<RunnerLinkEnd>? receive = null;
                try
                {
                    await _Handler.OnConnectedAsync(ack, session.Token).ConfigureAwait(false);
                    _Handler.OnStateChanged(RunnerLinkStateEnum.Connected, null, null);
                    receive = ReceiveLoopAsync(socket, session.Token, abort.Token);
                    Task<RunnerLinkEnd> send = SendLoopAsync(socket, control, wake, session.Token, abort.Token);
                    Task<RunnerLinkEnd> heartbeat = HeartbeatLoopAsync(session.Token);
                    Task<RunnerLinkEnd> first = await Task.WhenAny(receive, send, heartbeat).ConfigureAwait(false);
                    end = await first.ConfigureAwait(false);
                    session.Cancel();
                    // A write to a dead peer can hang, so it gets the same limit as the close.
                    await Task.WhenAny(QuietAsync(Task.WhenAll(send, heartbeat)), Task.Delay(_Timings.CloseTimeout)).ConfigureAwait(false);
                    if (!send.IsCompleted) abort.Cancel();
                    await QuietAsync(send).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    end = Dropped("Stopped.");
                }
                catch (Exception ex)
                {
                    // The link must outlive any fault: runs and their results depend on it.
                    _Log.Write(RunnerLogLevelEnum.Error, "The link failed: " + ex);
                    end = Dropped("The link failed: " + ex.Message);
                }
                finally
                {
                    session.Cancel();
                    lock (_Lock)
                    {
                        _Control = null;
                        _Wake = null;
                        _Session = null;
                    }
                }
                string? restart;
                lock (_Lock) restart = _RestartReason;
                if (restart != null) end = Dropped(restart);

                await CloseAsync(socket, end).ConfigureAwait(false);
                if (receive != null)
                {
                    // The receive loop ends when the server answers the close.
                    if (await Task.WhenAny(receive, Task.Delay(_Timings.CloseTimeout)).ConfigureAwait(false) != receive) abort.Cancel();
                    await QuietAsync(receive).ConfigureAwait(false);
                }
                return end;
            }
        }

        private async Task<RunnerLinkEnd?> ConnectAsync(ClientWebSocket socket, CancellationToken token)
        {
            using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                limit.CancelAfter(_Timings.ConnectTimeout);
                try
                {
                    await socket.ConnectAsync(_Address, limit.Token).ConfigureAwait(false);
                    return null;
                }
                catch (OperationCanceledException)
                {
                    return Dropped(token.IsCancellationRequested ? "Stopped." : "The server did not answer in time.");
                }
                catch (WebSocketException ex)
                {
                    if (socket.HttpStatusCode == HttpStatusCode.Unauthorized || socket.HttpStatusCode == HttpStatusCode.Forbidden)
                        return Refusal(RunnerErrorCodes.CredentialInvalid, "The server does not accept the credential of this runner. Enroll again if it was revoked.");
                    return Dropped("Could not connect to the server: " + (ex.InnerException ?? ex).Message);
                }
            }
        }

        private async Task<RunnerLinkEnd> CloseAsync(ClientWebSocket socket, RunnerLinkEnd end)
        {
            if (socket.State != WebSocketState.Open && socket.State != WebSocketState.CloseReceived) return end;
            using (CancellationTokenSource limit = new CancellationTokenSource(_Timings.CloseTimeout))
            {
                WebSocketCloseStatus status = end.Code == RunnerErrorCodes.MessageTooLarge ? WebSocketCloseStatus.MessageTooBig
                    : end.Code == RunnerErrorCodes.InvalidMessage || end.Code == RunnerErrorCodes.HandshakeRequired ? WebSocketCloseStatus.ProtocolError : WebSocketCloseStatus.NormalClosure;
                await QuietAsync(socket.CloseOutputAsync(status, end.Code ?? "", limit.Token)).ConfigureAwait(false);
            }
            return end;
        }

        private async Task SendAsync(ClientWebSocket socket, string text, CancellationToken token)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            await socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, token).ConfigureAwait(false);
        }

        private async Task<RunnerFrame> ReceiveAsync(ClientWebSocket socket, CancellationToken token)
        {
            byte[] buffer = ArrayPool<byte>.Shared.Rent(16384);
            try
            {
                using (MemoryStream message = new MemoryStream())
                {
                    while (true)
                    {
                        WebSocketReceiveResult part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                        if (part.MessageType == WebSocketMessageType.Close) return new RunnerFrame(null, false, Closed(part.CloseStatus, part.CloseStatusDescription));
                        if (message.Length + part.Count > RunnerProtocol.MaxMessageBytes)
                            return new RunnerFrame(null, false, Refusal(RunnerErrorCodes.MessageTooLarge, "The server sent a message of more than " + RunnerProtocol.MaxMessageBytes.ToString(CultureInfo.InvariantCulture) + " bytes."));
                        message.Write(buffer, 0, part.Count);
                        if (!part.EndOfMessage) continue;
                        if (part.MessageType != WebSocketMessageType.Text) return new RunnerFrame(null, true, null);
                        try
                        {
                            return new RunnerFrame(new UTF8Encoding(false, true).GetString(message.GetBuffer(), 0, (int)message.Length), false, null);
                        }
                        catch (DecoderFallbackException)
                        {
                            return new RunnerFrame(null, true, null);
                        }
                    }
                }
            }
            finally
            {
                // Messages can hold a key.
                ArrayPool<byte>.Shared.Return(buffer, true);
            }
        }

        private async Task<RunnerLinkEnd> ReceiveLoopAsync(ClientWebSocket socket, CancellationToken session, CancellationToken abort)
        {
            int unreadable = 0;
            while (true)
            {
                RunnerFrame frame;
                try
                {
                    frame = await ReceiveAsync(socket, abort).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is WebSocketException || ex is OperationCanceledException || ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException)
                {
                    return Dropped("The link broke: " + ex.Message);
                }
                if (frame.End != null) return frame.End;
                // While closing, wait for the answer to the close and do no more work.
                if (session.IsCancellationRequested) continue;

                RunnerMessage message;
                try
                {
                    if (frame.Unreadable) throw new RunnerProtocolException(RunnerErrorCodes.InvalidMessage, "The message is not UTF-8 text.");
                    message = RunnerProtocol.Deserialize(frame.Text);
                }
                catch (RunnerProtocolException ex)
                {
                    _Log.Write(RunnerLogLevelEnum.Warning, "A message from the server was ignored: " + ex.Message);
                    Post(new RunnerErrorMessage { Code = ex.Code, Message = ex.Message });
                    if (ex.Code != RunnerErrorCodes.UnknownType && ++unreadable >= _MaxUnreadable) return Refusal(RunnerErrorCodes.InvalidMessage, "The server sent too many messages that cannot be read.");
                    continue;
                }
                try
                {
                    if (message is RunnerHeartbeatAck answer)
                    {
                        Answered(answer.Sequence);
                    }
                    await _Handler.OnMessageAsync(message, session).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (session.IsCancellationRequested)
                {
                    // Closing.
                }
                catch (Exception ex)
                {
                    // One bad request must not end the link or the runs.
                    _Log.Write(RunnerLogLevelEnum.Error, "Handling " + message.Type + " failed: " + ex);
                    Post(new RunnerErrorMessage { CorrelationId = message.CorrelationId, Code = RunnerErrorCodes.InternalError, Message = "Handling " + message.Type + " failed." });
                }
                if (message is RunnerCredentialRevoked revoked) return Refusal(RunnerErrorCodes.CredentialRevoked, "The server revoked the credential" + (String.IsNullOrWhiteSpace(revoked.Reason) ? "" : ": " + revoked.Reason) + ".");
            }
        }

        private async Task<RunnerLinkEnd> SendLoopAsync(ClientWebSocket socket, Channel<RunnerMessage> control, SemaphoreSlim wake, CancellationToken session, CancellationToken abort)
        {
            try
            {
                while (true)
                {
                    await wake.WaitAsync(session).ConfigureAwait(false);
                    while (!session.IsCancellationRequested)
                    {
                        RunnerMessage? message;
                        string? text;
                        // Answers and heartbeats go before telemetry, so a long queue does not make the link look dead.
                        if (control.Reader.TryRead(out message)) text = _Secrets.ScrubMessage(RunnerProtocol.Serialize(message));
                        else text = _Handler.NextSequenced();
                        if (text == null) break;
                        await SendAsync(socket, text, abort).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return Dropped("Stopped.");
            }
            catch (Exception ex) when (ex is WebSocketException || ex is IOException || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                return Dropped("The link broke while sending: " + ex.Message);
            }
        }

        private async Task<RunnerLinkEnd> HeartbeatLoopAsync(CancellationToken session)
        {
            TimeSpan dead = _Timings.HeartbeatInterval * 3 > _Timings.DeadLinkTimeout ? _Timings.HeartbeatInterval * 3 : _Timings.DeadLinkTimeout;
            try
            {
                long sent = 0;
                bool worked = false;
                TimeSpan busy = _Timings.BusyHeartbeatInterval < _Timings.HeartbeatInterval ? _Timings.BusyHeartbeatInterval : _Timings.HeartbeatInterval;
                while (true)
                {
                    RunnerHeartbeat heartbeat = _Handler.BuildHeartbeat();
                    // Heartbeats carry the progress of runs. One more after the last run tells the server that the runner is free.
                    bool works = heartbeat.ActiveRuns.Any(r => !r.Finished);
                    TimeSpan rest = sent == 0 || works || worked ? TimeSpan.Zero : _Timings.HeartbeatInterval - Stopwatch.GetElapsedTime(sent);
                    if (rest > TimeSpan.Zero)
                    {
                        await Task.Delay(rest < busy ? rest : busy, session).ConfigureAwait(false);
                        continue;
                    }
                    lock (_HeartbeatLock)
                    {
                        if (Stopwatch.GetElapsedTime(_LastAnswerAt) >= dead) return Dropped("The server stopped answering.");
                        heartbeat.Sequence = ++_HeartbeatSequence;
                        heartbeat.RoundTripMs = _RoundTripMs;
                        _HeartbeatSentAt = Stopwatch.GetTimestamp();
                    }
                    heartbeat.Reconnects = Reconnects;
                    Post(heartbeat);
                    sent = Stopwatch.GetTimestamp();
                    worked = works;
                    await Task.Delay(busy, session).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                return Dropped("Stopped.");
            }
        }

        private void Answered(long sequence)
        {
            lock (_HeartbeatLock)
            {
                if (sequence < 1 || sequence > _HeartbeatSequence) return;
                _LastAnswerAt = Stopwatch.GetTimestamp();
                if (sequence == _HeartbeatSequence) _RoundTripMs = Stopwatch.GetElapsedTime(_HeartbeatSentAt).TotalMilliseconds;
            }
        }
    }
}

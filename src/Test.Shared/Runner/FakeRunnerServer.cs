namespace Test.Shared.Runner
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Net.WebSockets;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A Waffle server as far as a runner can see it, on real sockets. What it stored survives Stop and Start, like a
    /// database. It checks that sequenced messages arrive in order and that repeated ones are identical.
    /// </summary>
    public sealed class FakeRunnerServer : IDisposable
    {
        /// <summary>
        /// The credential it accepts.
        /// </summary>
        public const string Credential = "credential-0123456789-abcdef";

        private readonly object _Lock = new object();
        private readonly List<string> _Raw = new List<string>();
        private readonly List<RunnerMessage> _Messages = new List<RunnerMessage>();
        private readonly Dictionary<string, List<string>> _Stored = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        private readonly List<string> _Violations = new List<string>();
        private readonly List<FakeRunnerLink> _Links = new List<FakeRunnerLink>();
        private readonly List<long> _Attempts = new List<long>();
        private TcpListener? _Listener = null;
        private int _Duplicates = 0;

        /// <summary>
        /// Port, chosen once.
        /// </summary>
        public int Port { get; private set; } = 0;

        /// <summary>
        /// Address for enrollment.
        /// </summary>
        public string Url
        {
            get { return "http://127.0.0.1:" + Port.ToString(CultureInfo.InvariantCulture) + "/"; }
        }

        /// <summary>
        /// HTTP status that answers a connection instead of a WebSocket, or null.
        /// </summary>
        public int? RefuseWith { get; set; } = null;

        /// <summary>
        /// Whether to answer a handshake at all.
        /// </summary>
        public bool AnswerHandshake { get; set; } = true;

        /// <summary>
        /// Changes the answer to a handshake, or null.
        /// </summary>
        public Action<RunnerHandshake, RunnerHandshakeAck>? EditAck { get; set; } = null;

        /// <summary>
        /// Whether to acknowledge sequenced messages.
        /// </summary>
        public bool Acknowledge { get; set; } = true;

        /// <summary>
        /// Whether to answer heartbeats.
        /// </summary>
        public bool AnswerHeartbeats { get; set; } = true;

        /// <summary>
        /// Keys run:epoch of leases that are out of date.
        /// </summary>
        public HashSet<string> Stale { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Keys run:epoch of leases that are to stay paused.
        /// </summary>
        public HashSet<string> Paused { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>
        /// Called after each message, or null. Runs before the next message is read.
        /// </summary>
        public Func<FakeRunnerLink, RunnerMessage, Task>? Received { get; set; } = null;

        /// <summary>
        /// Answers an enrollment: status and body. Not null.
        /// </summary>
        public Func<string, KeyValuePair<int, string>> Enroll { get; set; } = body => new KeyValuePair<int, string>(404, "{}");

        /// <summary>
        /// Repeated messages that were received.
        /// </summary>
        public int Duplicates
        {
            get { lock (_Lock) return _Duplicates; }
        }

        /// <summary>
        /// Broken rules.
        /// </summary>
        public List<string> Violations
        {
            get { lock (_Lock) return _Violations.ToList(); }
        }

        /// <summary>
        /// Every text received, over all links.
        /// </summary>
        public List<string> Raw
        {
            get { lock (_Lock) return _Raw.ToList(); }
        }

        /// <summary>
        /// Every message received, over all links.
        /// </summary>
        public List<RunnerMessage> Messages
        {
            get { lock (_Lock) return _Messages.ToList(); }
        }

        /// <summary>
        /// Links opened, including closed ones.
        /// </summary>
        public List<FakeRunnerLink> Links
        {
            get { lock (_Lock) return _Links.ToList(); }
        }

        /// <summary>
        /// Times of connection attempts, in milliseconds.
        /// </summary>
        public List<long> Attempts
        {
            get { lock (_Lock) return _Attempts.ToList(); }
        }

        /// <summary>
        /// Instantiate and listen on a random loopback port.
        /// </summary>
        public FakeRunnerServer()
        {
            Start();
        }

        /// <summary>
        /// Listen again on the same port.
        /// </summary>
        public void Start()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, Port);
            // The port must be usable again at once after a restart.
            listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            _Listener = listener;
            _ = Task.Run(() => AcceptAsync(listener));
        }

        /// <summary>
        /// Stop listening and cut every link, as when the process is killed.
        /// </summary>
        public void Stop()
        {
            _Listener?.Stop();
            _Listener = null;
            foreach (FakeRunnerLink link in Links) link.Drop();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            Stop();
        }

        /// <summary>
        /// The open link.
        /// </summary>
        /// <returns>The newest link.</returns>
        /// <exception cref="InvalidOperationException">There is none.</exception>
        public FakeRunnerLink Link()
        {
            return Links.LastOrDefault() ?? throw new InvalidOperationException("No runner is connected.");
        }

        /// <summary>
        /// Messages stored for a lease, in order.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="epoch">Epoch.</param>
        /// <returns>Messages.</returns>
        public List<RunnerSequencedMessage> Stored(string runId, long epoch = 1)
        {
            lock (_Lock)
            {
                List<string>? found;
                return _Stored.TryGetValue(Key(runId, epoch), out found) ? found.Select(t => (RunnerSequencedMessage)RunnerProtocol.Deserialize(t)).ToList() : new List<RunnerSequencedMessage>();
            }
        }

        /// <summary>
        /// Records stored for a lease, joined and in order.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="epoch">Epoch.</param>
        /// <returns>Records.</returns>
        public List<RunnerRecord> Records(string runId, long epoch = 1)
        {
            RunnerRecordAssembler assembler = new RunnerRecordAssembler();
            List<RunnerRecord> ret = new List<RunnerRecord>();
            foreach (RunnerRecord part in Stored(runId, epoch).OfType<RunnerTelemetryBatch>().SelectMany(b => b.Records))
            {
                RunnerRecord? whole = assembler.Add(part);
                if (whole != null) ret.Add(whole);
            }
            return ret;
        }

        /// <summary>
        /// The end of a lease, or null.
        /// </summary>
        /// <param name="runId">Run.</param>
        /// <param name="epoch">Epoch.</param>
        /// <returns>Message.</returns>
        public RunnerRunCompleted? End(string runId, long epoch = 1)
        {
            return Stored(runId, epoch).OfType<RunnerRunCompleted>().FirstOrDefault();
        }

        private static string Key(string runId, long epoch)
        {
            return runId + ":" + epoch.ToString(CultureInfo.InvariantCulture);
        }

        private async Task AcceptAsync(TcpListener listener)
        {
            while (true)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException || ex is InvalidOperationException)
                {
                    return;
                }
                _ = Task.Run(() => ServeAsync(client));
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            try
            {
                using (client)
                {
                    client.NoDelay = true;
                    NetworkStream stream = client.GetStream();
                    StringBuilder head = new StringBuilder();
                    byte[] one = new byte[1];
                    while (!head.ToString().EndsWith("\r\n\r\n", StringComparison.Ordinal))
                    {
                        if (await stream.ReadAsync(one).ConfigureAwait(false) < 1) return;
                        head.Append((char)one[0]);
                    }
                    string[] lines = head.ToString().Split("\r\n");
                    Dictionary<string, string> headers = lines.Skip(1).Where(l => l.Contains(':', StringComparison.Ordinal)).ToDictionary(l => l.Substring(0, l.IndexOf(':')), l => l.Substring(l.IndexOf(':') + 1).Trim(), StringComparer.OrdinalIgnoreCase);
                    string path = lines[0].Split(' ')[1];
                    if (path.EndsWith("/" + RunnerProtocol.EnrollmentPath, StringComparison.Ordinal))
                    {
                        byte[] body = new byte[Int32.Parse(headers["Content-Length"], CultureInfo.InvariantCulture)];
                        await stream.ReadExactlyAsync(body).ConfigureAwait(false);
                        KeyValuePair<int, string> answer = Enroll(Encoding.UTF8.GetString(body));
                        await AnswerAsync(stream, answer.Key, answer.Value).ConfigureAwait(false);
                        return;
                    }
                    lock (_Lock) _Attempts.Add(Environment.TickCount64);
                    string? authorization;
                    headers.TryGetValue("Authorization", out authorization);
                    int? refuse = RefuseWith ?? (path.EndsWith("/" + RunnerProtocol.LinkPath, StringComparison.Ordinal) ? authorization == "Bearer " + Credential ? null : 401 : 404);
                    if (refuse != null)
                    {
                        await AnswerAsync(stream, refuse.Value, "").ConfigureAwait(false);
                        return;
                    }
                    string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(headers["Sec-WebSocket-Key"] + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
                    await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n")).ConfigureAwait(false);
                    using (WebSocket socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true }))
                    {
                        FakeRunnerLink link = new FakeRunnerLink(client, socket);
                        lock (_Lock) _Links.Add(link);
                        await ReadAsync(link).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is SocketException || ex is WebSocketException || ex is ObjectDisposedException || ex is InvalidOperationException || ex is OperationCanceledException)
            {
                // The link was cut, by the test or by the runner.
            }
        }

        private static async Task AnswerAsync(NetworkStream stream, int status, string body)
        {
            byte[] content = Encoding.UTF8.GetBytes(body);
            string location = status >= 300 && status < 400 ? "Location: http://127.0.0.1:1/\r\n" : "";
            await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 " + status.ToString(CultureInfo.InvariantCulture) + " Answer\r\n" + location + "Content-Type: application/json\r\nConnection: close\r\nContent-Length: " + content.Length.ToString(CultureInfo.InvariantCulture) + "\r\n\r\n")).ConfigureAwait(false);
            await stream.WriteAsync(content).ConfigureAwait(false);
        }

        private async Task ReadAsync(FakeRunnerLink link)
        {
            byte[] buffer = new byte[65536];
            bool first = true;
            while (true)
            {
                using (MemoryStream message = new MemoryStream())
                {
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await link.Socket.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).ConfigureAwait(false);
                        message.Write(buffer, 0, part.Count);
                    }
                    while (!part.EndOfMessage);
                    if (part.MessageType == WebSocketMessageType.Close)
                    {
                        link.ClosedByRunner = part.CloseStatus;
                        if (link.Socket.State == WebSocketState.CloseReceived) await link.Socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None).ConfigureAwait(false);
                        return;
                    }
                    string text = Encoding.UTF8.GetString(message.ToArray());
                    RunnerMessage parsed;
                    try
                    {
                        parsed = RunnerProtocol.Deserialize(text);
                    }
                    catch (RunnerProtocolException ex)
                    {
                        lock (_Lock) _Violations.Add("unreadable message: " + ex.Message);
                        continue;
                    }
                    if (first != parsed is RunnerHandshake) lock (_Lock) _Violations.Add("handshake expected once, first on the link");
                    first = false;
                    long acknowledged = 0;
                    lock (_Lock)
                    {
                        _Raw.Add(text);
                        _Messages.Add(parsed);
                        if (parsed is RunnerSequencedMessage sequenced && Acknowledge) acknowledged = Store(sequenced, text);
                    }
                    await AnswerAsync(link, parsed, acknowledged).ConfigureAwait(false);
                    if (Received != null) await Received(link, parsed).ConfigureAwait(false);
                }
            }
        }

        private long Store(RunnerSequencedMessage message, string text)
        {
            string key = Key(message.RunId, message.LeaseEpoch);
            List<string>? stored;
            if (!_Stored.TryGetValue(key, out stored)) _Stored[key] = stored = new List<string>();
            if (message.Sequence <= stored.Count)
            {
                _Duplicates++;
                if (stored[(int)message.Sequence - 1] != text) _Violations.Add("message " + key + ":" + message.Sequence + " changed when it was sent again");
            }
            else if (message.Sequence == stored.Count + 1)
            {
                if (stored.Count > 0 && RunnerProtocol.Deserialize(stored[stored.Count - 1]) is RunnerRunCompleted) _Violations.Add("a message followed the end of " + key);
                stored.Add(text);
            }
            else
            {
                _Violations.Add("gap in " + key + ": got " + message.Sequence + " after " + stored.Count);
            }
            return stored.Count;
        }

        private async Task AnswerAsync(FakeRunnerLink link, RunnerMessage message, long acknowledged)
        {
            switch (message)
            {
                case RunnerHandshake handshake:
                    if (!AnswerHandshake) return;
                    RunnerHandshakeAck ack = new RunnerHandshakeAck { Accepted = true, ProtocolVersion = RunnerProtocol.Version, ServerTimeUtc = DateTime.UtcNow };
                    foreach (RunnerActiveRun run in handshake.ActiveRuns)
                    {
                        long last;
                        lock (_Lock) last = _Stored.ContainsKey(Key(run.RunId, run.LeaseEpoch)) ? _Stored[Key(run.RunId, run.LeaseEpoch)].Count : 0;
                        ack.Runs.Add(new RunnerRunInstruction { RunId = run.RunId, LeaseEpoch = run.LeaseEpoch, LastSequence = last, Action = Stale.Contains(Key(run.RunId, run.LeaseEpoch)) ? RunnerInstructionEnum.Discard : Paused.Contains(Key(run.RunId, run.LeaseEpoch)) ? RunnerInstructionEnum.Pause : RunnerInstructionEnum.Continue });
                    }
                    EditAck?.Invoke(handshake, ack);
                    await link.SendAsync(ack).ConfigureAwait(false);
                    break;
                case RunnerHeartbeat heartbeat:
                    if (AnswerHeartbeats) await link.SendAsync(new RunnerHeartbeatAck { Sequence = heartbeat.Sequence, ServerTimeUtc = DateTime.UtcNow }).ConfigureAwait(false);
                    break;
                case RunnerSequencedMessage sequenced:
                    if (Stale.Contains(Key(sequenced.RunId, sequenced.LeaseEpoch)))
                        await link.SendAsync(new RunnerTelemetryAck { RunId = sequenced.RunId, LeaseEpoch = sequenced.LeaseEpoch, Sequence = 0, Accepted = false, Code = RunnerErrorCodes.StaleLease }).ConfigureAwait(false);
                    else if (Acknowledge)
                        await link.SendAsync(new RunnerTelemetryAck { RunId = sequenced.RunId, LeaseEpoch = sequenced.LeaseEpoch, Sequence = acknowledged, Accepted = true }).ConfigureAwait(false);
                    break;
                default:
                    break;
            }
        }
    }
}

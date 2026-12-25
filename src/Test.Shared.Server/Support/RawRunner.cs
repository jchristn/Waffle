namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Net.WebSockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Enrollment;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// A runner link that sends exactly what a test says, also what a real runner never would.
    /// </summary>
    public sealed class RawRunner : IDisposable
    {
        private readonly ClientWebSocket _Socket = new ClientWebSocket();

        /// <summary>
        /// Runner.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// Close code the server sent, or null.
        /// </summary>
        public int? CloseCode
        {
            get { return (int?)_Socket.CloseStatus; }
        }

        private RawRunner(string id)
        {
            Id = id;
        }

        /// <summary>
        /// Open the socket without a handshake.
        /// </summary>
        /// <param name="host">Server.</param>
        /// <param name="id">Runner to claim.</param>
        /// <param name="credential">Credential, or null for none.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Link.</returns>
        public static async Task<RawRunner> OpenAsync(ServerHost host, string id, string? credential, CancellationToken ct)
        {
            RawRunner ret = new RawRunner(id);
            if (credential != null) ret._Socket.Options.SetRequestHeader("Authorization", "Bearer " + credential);
            await ret._Socket.ConnectAsync(new Uri(host.Server.BaseUrl.Replace("http://", "ws://", StringComparison.Ordinal) + "/" + RunnerProtocol.LinkPath), ct).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// Open the socket and shake hands.
        /// </summary>
        /// <param name="host">Server.</param>
        /// <param name="credential">Runner and credential.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <param name="runs">Runs it says it holds.</param>
        /// <returns>Link whose next message is the answer to the handshake.</returns>
        public static async Task<RawRunner> ConnectAsync(ServerHost host, RunnerCredential credential, CancellationToken ct, params RunnerActiveRun[] runs)
        {
            RawRunner ret = await OpenAsync(host, credential.RunnerId, credential.Secret, ct).ConfigureAwait(false);
            await ret.SendAsync(Handshake(credential.RunnerId, runs), ct).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// A handshake.
        /// </summary>
        /// <param name="id">Runner.</param>
        /// <param name="runs">Runs it holds.</param>
        /// <param name="version">Protocol version.</param>
        /// <returns>Message.</returns>
        public static RunnerHandshake Handshake(string id, RunnerActiveRun[]? runs = null, string version = RunnerProtocol.Version)
        {
            return new RunnerHandshake
            {
                CorrelationId = "hello", RunnerId = id, Name = "raw", ProtocolVersion = version, WaffleVersion = "0.2.0", Platform = "test", Architecture = "x", SentUtc = DateTime.UtcNow, MaxRuns = 1,
                Capabilities = new List<string> { RunnerCapabilities.Api, RunnerCapabilities.Judge, RunnerCapabilities.Suites }, ActiveRuns = new List<RunnerActiveRun>(runs ?? Array.Empty<RunnerActiveRun>())
            };
        }

        /// <summary>
        /// Send a message.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task SendAsync(RunnerMessage message, CancellationToken ct)
        {
            return SendTextAsync(RunnerProtocol.Serialize(message), ct);
        }

        /// <summary>
        /// Send any text.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Task.</returns>
        public async Task SendTextAsync(string text, CancellationToken ct)
        {
            await _Socket.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, ct).ConfigureAwait(false);
        }

        /// <summary>
        /// Receive the next message.
        /// </summary>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Message, or null when the server closed the link.</returns>
        public async Task<RunnerMessage?> ReceiveAsync(CancellationToken ct)
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(30));
            using MemoryStream all = new MemoryStream();
            byte[] buffer = new byte[65536];
            while (true)
            {
                WebSocketReceiveResult part = await _Socket.ReceiveAsync(buffer, limit.Token).ConfigureAwait(false);
                if (part.MessageType == WebSocketMessageType.Close) return null;
                await all.WriteAsync(buffer.AsMemory(0, part.Count), ct).ConfigureAwait(false);
                if (part.EndOfMessage) return RunnerProtocol.Deserialize(Encoding.UTF8.GetString(all.ToArray()));
            }
        }

        /// <summary>
        /// Receive messages until one of a type comes.
        /// </summary>
        /// <typeparam name="T">Type.</typeparam>
        /// <param name="ct">Cancellation token.</param>
        /// <returns>Message.</returns>
        public async Task<T> ReceiveAsync<T>(CancellationToken ct) where T : RunnerMessage
        {
            while (true)
            {
                RunnerMessage? message = await ReceiveAsync(ct).ConfigureAwait(false);
                if (message is T found) return found;
                if (message == null) throw new InvalidOperationException("The link closed with " + CloseCode + " before a " + typeof(T).Name + " came.");
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Socket.Dispose();
        }
    }
}

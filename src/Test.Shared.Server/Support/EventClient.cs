namespace Test.Shared.Server.Support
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

    /// <summary>
    /// A client of the event socket.
    /// </summary>
    public sealed class EventClient : IDisposable
    {
        private readonly ClientWebSocket _Socket = new ClientWebSocket();

        /// <summary>Every message received, oldest first.</summary>
        public List<JsonElement> Received { get; } = new List<JsonElement>();

        /// <summary>Close code, or null while the socket is open.</summary>
        public int? CloseCode
        {
            get { return (int?)_Socket.CloseStatus; }
        }

        /// <summary>
        /// Connect.
        /// </summary>
        /// <param name="host">Server.</param>
        /// <param name="headers">Headers.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Client.</returns>
        public static async Task<EventClient> ConnectAsync(ServerHost host, Dictionary<string, string>? headers, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(host);
            EventClient ret = new EventClient();
            if (headers != null) foreach (KeyValuePair<string, string> header in headers) ret._Socket.Options.SetRequestHeader(header.Key, header.Value);
            await ret._Socket.ConnectAsync(new Uri(host.Server.BaseUrl.Replace("http://", "ws://", StringComparison.Ordinal) + "/api/v1/events"), token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// Connect with the token of a client and wait for the welcome.
        /// </summary>
        /// <param name="host">Server.</param>
        /// <param name="client">Client.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Client.</returns>
        public static async Task<EventClient> SignInAsync(ServerHost host, ApiClient client, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(client);
            EventClient ret = await ConnectAsync(host, null, token).ConfigureAwait(false);
            await ret.SendAsync(new { type = "authenticate", token = client.Token }, token).ConfigureAwait(false);
            await ret.NextAsync("welcome", token).ConfigureAwait(false);
            return ret;
        }

        /// <summary>
        /// Send a message.
        /// </summary>
        /// <param name="message">Object, or text to send as it is.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public Task SendAsync(object message, CancellationToken token)
        {
            return _Socket.SendAsync(Encoding.UTF8.GetBytes(message as string ?? ServerJson.Serialize(message)), WebSocketMessageType.Text, true, token);
        }

        /// <summary>
        /// Wait for the next message of a type. Others are collected and passed over.
        /// </summary>
        /// <param name="type">Type.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Message.</returns>
        public async Task<JsonElement> NextAsync(string type, CancellationToken token)
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(20));
            while (true)
            {
                JsonElement? message = await ReadAsync(limit.Token).ConfigureAwait(false);
                if (message == null) throw new InvalidOperationException("The server closed the socket with " + CloseCode + " while a message of the type " + type + " was expected.");
                if (message.Value.GetProperty("type").GetString() == type) return message.Value;
            }
        }

        /// <summary>
        /// Read until the server closes the socket.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Close code.</returns>
        public async Task<int> ClosedAsync(CancellationToken token)
        {
            using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token);
            limit.CancelAfter(TimeSpan.FromSeconds(20));
            while (await ReadAsync(limit.Token).ConfigureAwait(false) != null) continue;
            return CloseCode ?? 0;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Socket.Dispose();
        }

        private async Task<JsonElement?> ReadAsync(CancellationToken token)
        {
            byte[] buffer = new byte[65536];
            using MemoryStream memory = new MemoryStream();
            while (true)
            {
                WebSocketReceiveResult part = await _Socket.ReceiveAsync(new ArraySegment<byte>(buffer), token).ConfigureAwait(false);
                if (part.MessageType == WebSocketMessageType.Close) return null;
                memory.Write(buffer, 0, part.Count);
                if (!part.EndOfMessage) continue;
                JsonElement ret = JsonDocument.Parse(memory.ToArray()).RootElement;
                Received.Add(ret);
                return ret;
            }
        }
    }
}

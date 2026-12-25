namespace Test.Shared.Runner
{
    using System;
    using System.IO;
    using System.Net.Sockets;
    using System.Net.WebSockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// One WebSocket link of the fake server.
    /// </summary>
    public sealed class FakeRunnerLink
    {
        private readonly SemaphoreSlim _Send = new SemaphoreSlim(1, 1);

        /// <summary>
        /// Client connection.
        /// </summary>
        public TcpClient Client { get; }

        /// <summary>
        /// Socket.
        /// </summary>
        public WebSocket Socket { get; }

        /// <summary>
        /// Status with which the runner closed the link, or null.
        /// </summary>
        public WebSocketCloseStatus? ClosedByRunner { get; set; } = null;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="client">Client connection.</param>
        /// <param name="socket">Socket.</param>
        public FakeRunnerLink(TcpClient client, WebSocket socket)
        {
            ArgumentNullException.ThrowIfNull(client);
            ArgumentNullException.ThrowIfNull(socket);
            Client = client;
            Socket = socket;
        }

        /// <summary>
        /// Send a message.
        /// </summary>
        /// <param name="message">Message.</param>
        /// <returns>Task.</returns>
        public Task SendAsync(RunnerMessage message)
        {
            return SendRawAsync(Encoding.UTF8.GetBytes(RunnerProtocol.Serialize(message)), WebSocketMessageType.Text);
        }

        /// <summary>
        /// Send any bytes.
        /// </summary>
        /// <param name="bytes">Bytes.</param>
        /// <param name="type">Message type.</param>
        /// <returns>Task.</returns>
        public async Task SendRawAsync(byte[] bytes, WebSocketMessageType type)
        {
            await _Send.WaitAsync().ConfigureAwait(false);
            try
            {
                await Socket.SendAsync(new ArraySegment<byte>(bytes), type, true, CancellationToken.None).ConfigureAwait(false);
            }
            finally
            {
                _Send.Release();
            }
        }

        /// <summary>
        /// Close with a status.
        /// </summary>
        /// <param name="status">Status.</param>
        /// <param name="reason">Reason.</param>
        /// <returns>Task.</returns>
        public Task CloseAsync(int status, string reason)
        {
            return Socket.CloseOutputAsync((WebSocketCloseStatus)status, reason, CancellationToken.None);
        }

        /// <summary>
        /// Cut the connection without a goodbye.
        /// </summary>
        public void Drop()
        {
            try
            {
                Client.Client.LingerState = new LingerOption(true, 0);
                Client.Close();
            }
            catch (Exception ex) when (ex is ObjectDisposedException || ex is SocketException || ex is NullReferenceException)
            {
                // Gone already.
            }
        }
    }
}

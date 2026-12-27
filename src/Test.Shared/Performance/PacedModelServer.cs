namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Hosting;

    /// <summary>
    /// A loopback HTTP server that sends each chunk at a scripted moment. It writes to the socket itself, so nothing
    /// between the script and the client buffers. Thread safe.
    /// </summary>
    public sealed class PacedModelServer : IDisposable
    {
        private readonly TcpListener _Listener = new TcpListener(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _Stop = new CancellationTokenSource();
        private readonly Func<PacedRequest, PacedReply> _Reply;
        private readonly object _Lock = new object();
        private readonly List<PacedRequest> _Requests = new List<PacedRequest>();
        private int _InFlight = 0;
        private int _Peak = 0;

        /// <summary>
        /// Base URL without a path.
        /// </summary>
        public string BaseUrl { get; }

        /// <summary>
        /// Requests received so far (a copy).
        /// </summary>
        public List<PacedRequest> Requests
        {
            get { lock (_Lock) return new List<PacedRequest>(_Requests); }
        }

        /// <summary>
        /// Most requests that were answered at the same time.
        /// </summary>
        public int Peak
        {
            get { lock (_Lock) return _Peak; }
        }

        /// <summary>
        /// Start on a free port.
        /// </summary>
        /// <param name="reply">Reply for a request. Not null.</param>
        public PacedModelServer(Func<PacedRequest, PacedReply> reply)
        {
            ArgumentNullException.ThrowIfNull(reply);
            _Reply = reply;
            _Listener.Start(256);
            BaseUrl = "http://127.0.0.1:" + ((IPEndPoint)_Listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
            _ = Task.Run(AcceptAsync);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Stop.Cancel();
            _Listener.Stop();
        }

        private async Task AcceptAsync()
        {
            while (!_Stop.IsCancellationRequested)
            {
                try
                {
                    TcpClient client = await _Listener.AcceptTcpClientAsync(_Stop.Token).ConfigureAwait(false);
                    client.NoDelay = true;
                    _ = Task.Run(() => ServeAsync(client));
                }
                catch (Exception ex) when (ex is OperationCanceledException || ex is SocketException || ex is ObjectDisposedException)
                {
                    return;
                }
            }
        }

        private async Task ServeAsync(TcpClient client)
        {
            using (client)
            {
                try
                {
                    NetworkStream stream = client.GetStream();
                    while (true)
                    {
                        PacedRequest? request = await ReadAsync(stream).ConfigureAwait(false);
                        if (request == null || !await AnswerAsync(client, stream, request).ConfigureAwait(false)) return;
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException || ex is IOException || ex is SocketException || ex is ObjectDisposedException)
                {
                    // The client left or the server is stopping.
                }
            }
        }

        private async Task<PacedRequest?> ReadAsync(NetworkStream stream)
        {
            MemoryStream head = new MemoryStream();
            byte[] one = new byte[1];
            while (true)
            {
                if (await stream.ReadAsync(one.AsMemory(), _Stop.Token).ConfigureAwait(false) < 1) return null;
                head.WriteByte(one[0]);
                if (one[0] == '\n' && head.Length >= 4 && Encoding.ASCII.GetString(head.GetBuffer(), (int)head.Length - 4, 4) == "\r\n\r\n") break;
            }
            string headers = Encoding.ASCII.GetString(head.ToArray());
            string[] lines = headers.Split("\r\n");
            string[] first = lines[0].Split(' ');
            int length = 0;
            foreach (string line in lines)
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = Int32.Parse(line.Substring(15).Trim(), CultureInfo.InvariantCulture);
            byte[] body = new byte[length];
            await stream.ReadExactlyAsync(body.AsMemory(), _Stop.Token).ConfigureAwait(false);
            lock (_Lock)
            {
                PacedRequest ret = new PacedRequest(_Requests.Count, first[0], first[1], headers, Encoding.UTF8.GetString(body));
                _Requests.Add(ret);
                return ret;
            }
        }

        private async Task<bool> AnswerAsync(TcpClient client, NetworkStream stream, PacedRequest request)
        {
            lock (_Lock) _Peak = Math.Max(_Peak, ++_InFlight);
            try
            {
                PacedReply reply = _Reply(request);
                if (reply.HeaderDelayMs > 0) await Task.Delay(reply.HeaderDelayMs, _Stop.Token).ConfigureAwait(false);
                await WriteAsync(stream, "HTTP/1.1 " + reply.Status.ToString(CultureInfo.InvariantCulture) + " Scripted\r\nContent-Type: " + reply.MediaType + "\r\nTransfer-Encoding: chunked\r\n" + String.Concat(reply.Headers.Select(h => h.Key + ": " + h.Value + "\r\n")) + "\r\n").ConfigureAwait(false);
                foreach (ScriptedChunk chunk in reply.Chunks)
                {
                    if (chunk.DelayMs != 0) await Task.Delay(chunk.DelayMs, _Stop.Token).ConfigureAwait(false);
                    if (chunk.Break)
                    {
                        client.LingerState = new LingerOption(true, 0);
                        return false;
                    }
                    // A chunk of length 0 is the end of a reply. The end below would then be read as the start of the next one.
                    if (chunk.Data.Length == 0) continue;
                    await WriteAsync(stream, chunk.Data.Length.ToString("x", CultureInfo.InvariantCulture) + "\r\n").ConfigureAwait(false);
                    await stream.WriteAsync(chunk.Data.AsMemory(), _Stop.Token).ConfigureAwait(false);
                    await WriteAsync(stream, "\r\n").ConfigureAwait(false);
                }
                lock (_Lock) _InFlight--;
                await WriteAsync(stream, "0\r\n\r\n").ConfigureAwait(false);
                return true;
            }
            catch
            {
                lock (_Lock) _InFlight--;
                throw;
            }
        }

        private async Task WriteAsync(NetworkStream stream, string text)
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(text).AsMemory(), _Stop.Token).ConfigureAwait(false);
        }
    }
}

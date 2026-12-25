namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Concurrent;
    using System.IO;
    using System.IO.Compression;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading.Tasks;

    /// <summary>
    /// An OTLP collector over HTTP that keeps what it gets.
    /// </summary>
    public sealed class OtlpReceiver : IDisposable
    {
        private readonly HttpListener _Listener;
        private readonly ConcurrentQueue<string> _Bodies = new ConcurrentQueue<string>();

        /// <summary>
        /// Address for the <c>metrics.otlpEndpoint</c> setting.
        /// </summary>
        public string Endpoint { get; }

        /// <summary>
        /// Start on a free port.
        /// </summary>
        public OtlpReceiver()
        {
            for (int attempt = 0; ; attempt++)
            {
                using (TcpListener probe = new TcpListener(IPAddress.Loopback, 0))
                {
                    probe.Start();
                    Endpoint = "http://127.0.0.1:" + ((IPEndPoint)probe.LocalEndpoint).Port;
                }
                _Listener = new HttpListener();
                _Listener.Prefixes.Add(Endpoint + "/");
                try
                {
                    _Listener.Start();
                    break;
                }
                catch (HttpListenerException) when (attempt < 5)
                {
                    // Another process took the port.
                }
            }
            _ = Task.Run(ListenAsync);
        }

        /// <summary>
        /// Everything that came to one path, as text. Strings in protocol buffers are readable in it.
        /// </summary>
        /// <param name="signal"><c>logs</c>, <c>metrics</c> or <c>traces</c>.</param>
        /// <returns>Text.</returns>
        public string Received(string signal)
        {
            string start = "/v1/" + signal + "\n";
            return String.Concat(_Bodies.Where(b => b.StartsWith(start, StringComparison.Ordinal)));
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Listener.Close();
        }

        private async Task ListenAsync()
        {
            try
            {
                while (true)
                {
                    HttpListenerContext context = await _Listener.GetContextAsync().ConfigureAwait(false);
                    using MemoryStream body = new MemoryStream();
                    Stream input = context.Request.Headers["Content-Encoding"] == "gzip" ? new GZipStream(context.Request.InputStream, CompressionMode.Decompress) : context.Request.InputStream;
                    await using (input.ConfigureAwait(false)) await input.CopyToAsync(body).ConfigureAwait(false);
                    _Bodies.Enqueue(context.Request.Url!.AbsolutePath + "\n" + Encoding.UTF8.GetString(body.ToArray()));
                    context.Response.ContentType = "application/x-protobuf";
                    context.Response.Close();
                }
            }
            catch (Exception e) when (e is HttpListenerException || e is ObjectDisposedException)
            {
                // Closed.
            }
        }
    }
}

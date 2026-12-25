namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Concurrent;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Text;
    using System.Threading.Tasks;

    /// <summary>
    /// A small HTTP server that sends every request somewhere else.
    /// </summary>
    public sealed class RedirectServer : IDisposable
    {
        private readonly TcpListener _Listener = new TcpListener(IPAddress.Loopback, 0);

        /// <summary>Address to send requests to.</summary>
        public string BaseUrl { get; }

        /// <summary>Target of the redirect.</summary>
        public string Target { get; set; } = "";

        /// <summary>Requests received, with headers.</summary>
        public ConcurrentQueue<string> Requests { get; } = new ConcurrentQueue<string>();

        /// <summary>
        /// Start listening.
        /// </summary>
        public RedirectServer()
        {
            _Listener.Start();
            BaseUrl = "http://127.0.0.1:" + ((IPEndPoint)_Listener.LocalEndpoint).Port.ToString(CultureInfo.InvariantCulture);
            _ = Task.Run(AcceptAsync);
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Listener.Stop();
        }

        private async Task AcceptAsync()
        {
            while (true)
            {
                try
                {
                    using TcpClient client = await _Listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    using NetworkStream stream = client.GetStream();
                    using StreamReader reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
                    StringBuilder head = new StringBuilder();
                    string? line;
                    while (!String.IsNullOrEmpty(line = await reader.ReadLineAsync().ConfigureAwait(false))) head.AppendLine(line);
                    string text = head.ToString();
                    Requests.Enqueue(text);
                    string? length = text.Split('\n').FirstOrDefault(l => l.StartsWith("content-length:", StringComparison.OrdinalIgnoreCase));
                    int body = length == null ? 0 : Int32.Parse(length.Substring(15).Trim(), CultureInfo.InvariantCulture);
                    char[] buffer = new char[4096];
                    while (body > 0)
                    {
                        int count = await reader.ReadAsync(buffer, 0, Math.Min(body, buffer.Length)).ConfigureAwait(false);
                        if (count < 1) break;
                        body -= count;
                    }
                    await stream.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 307 Temporary Redirect\r\nLocation: " + Target + "\r\nContent-Length: 0\r\nConnection: close\r\n\r\n")).ConfigureAwait(false);
                }
                catch (IOException)
                {
                    // The client is gone.
                }
                catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is InvalidOperationException)
                {
                    return;
                }
            }
        }
    }
}

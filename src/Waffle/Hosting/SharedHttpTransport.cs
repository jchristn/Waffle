namespace Waffle.Hosting
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// The default transport: one pooled handler shared by every subject in the process. It measures name lookup,
    /// connection and TLS time for requests that open a connection.
    /// </summary>
    public sealed class SharedHttpTransport : IHttpTransport
    {
        private readonly SocketsHttpHandler _Handler;

        /// <summary>
        /// The shared instance.
        /// </summary>
        public static SharedHttpTransport Instance { get; } = new SharedHttpTransport();

        private SharedHttpTransport()
        {
            _Handler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                AutomaticDecompression = DecompressionMethods.All,
                MaxConnectionsPerServer = 256,
                ConnectCallback = ConnectAsync,
                PlaintextStreamFilter = AfterTls
            };
        }

        /// <inheritdoc />
        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            return _Handler;
        }

        private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
        {
            ConnectionTiming? timing;
            context.InitialRequestMessage.Options.TryGetValue(ConnectionTiming.Key, out timing);
            Socket socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                long start = Stopwatch.GetTimestamp();
                IPAddress? literal;
                IPAddress[] addresses = IPAddress.TryParse(context.DnsEndPoint.Host, out literal)
                    ? new IPAddress[] { literal }
                    : await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token).ConfigureAwait(false);
                long resolved = Stopwatch.GetTimestamp();
                await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, token).ConfigureAwait(false);
                long connected = Stopwatch.GetTimestamp();
                if (timing != null)
                {
                    timing.Opened = true;
                    timing.DnsMs = Stopwatch.GetElapsedTime(start, resolved).TotalMilliseconds;
                    timing.ConnectMs = Stopwatch.GetElapsedTime(resolved, connected).TotalMilliseconds;
                    timing.ConnectedTimestamp = connected;
                }
                return new NetworkStream(socket, true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        private static ValueTask<Stream> AfterTls(SocketsHttpPlaintextStreamFilterContext context, CancellationToken token)
        {
            ConnectionTiming? timing;
            if (context.InitialRequestMessage.Options.TryGetValue(ConnectionTiming.Key, out timing) && timing.Opened
                && String.Equals(context.InitialRequestMessage.RequestUri?.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                timing.TlsMs = Stopwatch.GetElapsedTime(timing.ConnectedTimestamp).TotalMilliseconds;
            return new ValueTask<Stream>(context.PlaintextStream);
        }
    }
}

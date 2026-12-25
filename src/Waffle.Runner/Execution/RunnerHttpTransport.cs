namespace Waffle.Runner.Execution
{
    using System;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// HTTP for addresses that a server chose: follows no redirects, so a key cannot travel to another host, uses no proxy,
    /// and does not connect to link-local or cloud metadata addresses, whatever name resolves to them. It measures new
    /// connections like the transport of the library. Thread safe.
    /// </summary>
    public sealed class RunnerHttpTransport : IHttpTransport, IDisposable
    {
        private static readonly HttpRequestOptionsKey<long> _Connected = new HttpRequestOptionsKey<long>("waffle.runner.connected");
        // Addresses at which cloud providers answer a machine with its credentials, next to 169.254.0.0/16.
        private static readonly IPAddress[] _Metadata = new IPAddress[]
        {
            IPAddress.Parse("fd00:ec2::254"), IPAddress.Parse("fd20:ce::254"), IPAddress.Parse("100.100.100.200"), IPAddress.Parse("168.63.129.16"), IPAddress.Parse("192.0.0.192")
        };
        private readonly HttpMessageHandler _Limited;

        /// <summary>
        /// Largest response that is read, after decompression, in bytes.
        /// </summary>
        public const long MaxResponseBytes = 64 * 1024 * 1024;

        /// <summary>
        /// Instantiate.
        /// </summary>
        public RunnerHttpTransport()
        {
            SocketsHttpHandler handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 256,
                // A proxy would look the name up itself and connect where the check below cannot see it.
                UseProxy = false,
                MaxResponseHeadersLength = 64,
                ConnectCallback = ConnectAsync,
                PlaintextStreamFilter = AfterTls
            };
            _Limited = new RunnerSizeHandler(handler, MaxResponseBytes);
        }

        /// <inheritdoc />
        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            return _Limited;
        }

        /// <summary>
        /// Whether the runner refuses to connect to an address.
        /// </summary>
        /// <param name="address">Address. Not null.</param>
        /// <returns>True for link-local and metadata addresses.</returns>
        /// <exception cref="ArgumentNullException">Address is null.</exception>
        public static bool IsBlocked(IPAddress address)
        {
            ArgumentNullException.ThrowIfNull(address);
            byte[] b = address.GetAddressBytes();
            if (b.Length == 16)
            {
                // Without the scope, which a link-local literal can carry.
                IPAddress plain = new IPAddress(b);
                if (plain.IsIPv6LinkLocal || _Metadata.Contains(plain)) return true;
                int inner = Inner(b);
                if (inner < 0) return false;
                b = b.AsSpan(inner, 4).ToArray();
            }
            return b[0] == 169 && b[1] == 254 || _Metadata.Contains(new IPAddress(b));
        }

        /// <summary>
        /// Close the connections.
        /// </summary>
        public void Dispose()
        {
            _Limited.Dispose();
        }

        // Where an IPv6 address holds an IPv4 address that the network may deliver it to, or -1.
        private static int Inner(byte[] b)
        {
            bool zeros = b.Take(10).All(x => x == 0);
            // ::ffff:a.b.c.d, ::a.b.c.d and ::ffff:0:a.b.c.d.
            if (zeros && (b[10] == 0xff && b[11] == 0xff || b[10] == 0 && b[11] == 0)) return 12;
            if (b.Take(8).All(x => x == 0) && b[8] == 0xff && b[9] == 0xff && b[10] == 0 && b[11] == 0) return 12;
            // NAT64: 64:ff9b::/96 and the local 64:ff9b:1::/48 with the address at the end.
            if (b[0] == 0 && b[1] == 0x64 && b[2] == 0xff && b[3] == 0x9b) return 12;
            // 6to4: 2002:a.b.c.d::/48.
            return b[0] == 0x20 && b[1] == 0x02 ? 2 : -1;
        }

        private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
        {
            ConnectionTiming? timing;
            context.InitialRequestMessage.Options.TryGetValue(ConnectionTiming.Key, out timing);
            long start = Stopwatch.GetTimestamp();
            IPAddress? literal;
            IPAddress[] found = IPAddress.TryParse(context.DnsEndPoint.Host, out literal) ? new IPAddress[] { literal } : await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token).ConfigureAwait(false);
            IPAddress[] allowed = found.Where(a => !IsBlocked(a)).ToArray();
            if (allowed.Length < 1) throw new HttpRequestException("The address of " + context.DnsEndPoint.Host + " is link-local or a metadata address, which this runner never contacts.");
            long resolved = Stopwatch.GetTimestamp();
            Socket socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, token).ConfigureAwait(false);
                if (timing != null)
                {
                    long connected = Stopwatch.GetTimestamp();
                    timing.Opened = true;
                    timing.DnsMs = Stopwatch.GetElapsedTime(start, resolved).TotalMilliseconds;
                    timing.ConnectMs = Stopwatch.GetElapsedTime(resolved, connected).TotalMilliseconds;
                    context.InitialRequestMessage.Options.Set(_Connected, connected);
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
            HttpRequestMessage request = context.InitialRequestMessage;
            ConnectionTiming? timing;
            long connected;
            if (request.Options.TryGetValue(ConnectionTiming.Key, out timing) && request.Options.TryGetValue(_Connected, out connected)
                && String.Equals(request.RequestUri?.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
                timing.TlsMs = Stopwatch.GetElapsedTime(connected).TotalMilliseconds;
            return new ValueTask<Stream>(context.PlaintextStream);
        }
    }
}

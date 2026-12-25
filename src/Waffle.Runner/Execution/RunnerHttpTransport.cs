namespace Waffle.Runner.Execution
{
    using System;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// HTTP for addresses that a server chose: follows no redirects, so a key cannot travel to another host, and does not
    /// connect to link-local or cloud metadata addresses, whatever name resolves to them. Thread safe.
    /// </summary>
    public sealed class RunnerHttpTransport : IHttpTransport, IDisposable
    {
        private static readonly IPAddress _Metadata6 = IPAddress.Parse("fd00:ec2::254");
        private readonly SocketsHttpHandler _Handler;

        /// <summary>
        /// Instantiate.
        /// </summary>
        public RunnerHttpTransport()
        {
            _Handler = new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                MaxConnectionsPerServer = 256,
                ConnectCallback = ConnectAsync
            };
        }

        /// <inheritdoc />
        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            ArgumentNullException.ThrowIfNull(endpoint);
            return _Handler;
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
            IPAddress a = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
            if (a.AddressFamily == AddressFamily.InterNetworkV6) return a.IsIPv6LinkLocal || a.Equals(_Metadata6);
            byte[] b = a.GetAddressBytes();
            return b[0] == 169 && b[1] == 254;
        }

        /// <summary>
        /// Close the connections.
        /// </summary>
        public void Dispose()
        {
            _Handler.Dispose();
        }

        private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
        {
            IPAddress? literal;
            IPAddress[] found = IPAddress.TryParse(context.DnsEndPoint.Host, out literal) ? new IPAddress[] { literal } : await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token).ConfigureAwait(false);
            IPAddress[] allowed = found.Where(a => !IsBlocked(a)).ToArray();
            if (allowed.Length < 1) throw new HttpRequestException("The address of " + context.DnsEndPoint.Host + " is link-local or a metadata address, which this runner never contacts.");
            Socket socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, token).ConfigureAwait(false);
                return new NetworkStream(socket, true);
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }
    }
}

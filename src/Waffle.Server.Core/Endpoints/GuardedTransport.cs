namespace Waffle.Server.Core.Endpoints
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Hosting;

    /// <summary>
    /// The connection layer of every model request the server makes. It connects only to addresses the guard allows, so a
    /// name that changes its address between the check and the connection cannot get around it.
    /// </summary>
    public sealed class GuardedTransport : IHttpTransport, IDisposable
    {
        private readonly EndpointGuard _Guard;
        private readonly GuardedHandler _Handler;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="guard">Guard.</param>
        public GuardedTransport(EndpointGuard guard)
        {
            _Guard = Require.NotNull(guard, nameof(guard));
            _Handler = new GuardedHandler(guard, new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                // A proxy would make the connection itself, out of reach of the guard.
                UseProxy = false,
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                ConnectTimeout = TimeSpan.FromSeconds(15),
                ConnectCallback = ConnectAsync
            });
        }

        /// <inheritdoc />
        public HttpMessageHandler GetHandler(Uri endpoint)
        {
            Require.NotNull(endpoint, nameof(endpoint));
            return _Handler;
        }

        /// <inheritdoc />
        public void Dispose()
        {
            _Handler.Dispose();
        }

        private async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken token)
        {
            IReadOnlyList<IPAddress> addresses = await _Guard.ResolveAsync(context.DnsEndPoint.Host, token).ConfigureAwait(false);
            if (addresses.Count < 1) throw new SocketException((int)SocketError.HostNotFound);
            Socket socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                await socket.ConnectAsync(addresses.ToArray(), context.DnsEndPoint.Port, token).ConfigureAwait(false);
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

namespace Waffle.Server.Core.Endpoints
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Sockets;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core.Errors;

    /// <summary>
    /// Finds out quickly whether an address swallows connections, so that somebody who waits for an answer hears of it
    /// long before the time limit of a request ends.
    /// </summary>
    public sealed class ConnectionCheck
    {
        /// <summary>
        /// Shortest time limit.
        /// </summary>
        public static readonly TimeSpan MinLimit = TimeSpan.FromMilliseconds(10);

        /// <summary>
        /// Longest time limit.
        /// </summary>
        public static readonly TimeSpan MaxLimit = TimeSpan.FromSeconds(15);

        /// <summary>
        /// Time limit. Default 4 seconds, which leaves room for two lost packets.
        /// </summary>
        public TimeSpan Limit { get; }

        private readonly EndpointGuard _Guard;
        private readonly Func<IPAddress[], int, CancellationToken, Task> _Connect;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="guard">Guard. Only addresses that it allows are tried.</param>
        /// <param name="limit">Time limit from <see cref="MinLimit"/> to <see cref="MaxLimit"/>, or null for the default.</param>
        /// <param name="connect">How to connect, or null for TCP.</param>
        /// <exception cref="ArgumentOutOfRangeException">The limit is out of range.</exception>
        public ConnectionCheck(EndpointGuard guard, TimeSpan? limit = null, Func<IPAddress[], int, CancellationToken, Task>? connect = null)
        {
            _Guard = Require.NotNull(guard, nameof(guard));
            if (limit < MinLimit || limit > MaxLimit) throw new ArgumentOutOfRangeException(nameof(limit), limit, "The limit must be from " + MinLimit + " to " + MaxLimit + ".");
            Limit = limit ?? TimeSpan.FromSeconds(4);
            _Connect = connect ?? ConnectAsync;
        }

        /// <summary>
        /// Whether an address swallows connections: it neither accepts nor refuses one within the limit. Every other
        /// problem gives false, because the request that follows reports it better.
        /// </summary>
        /// <param name="uri">Address.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True when nothing answered in time.</returns>
        public async Task<bool> IsSilentAsync(Uri uri, CancellationToken token = default)
        {
            Require.NotNull(uri, nameof(uri));
            using (CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                limit.CancelAfter(Limit);
                try
                {
                    IReadOnlyList<IPAddress> addresses = await _Guard.ResolveAsync(uri, limit.Token).ConfigureAwait(false);
                    if (addresses.Count > 0) await _Connect(addresses.ToArray(), uri.Port, limit.Token).ConfigureAwait(false);
                    return false;
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    return true;
                }
                catch (SocketException)
                {
                    token.ThrowIfCancellationRequested();
                    return limit.IsCancellationRequested;
                }
                catch (ServerException)
                {
                    return false;
                }
            }
        }

        private static async Task ConnectAsync(IPAddress[] addresses, int port, CancellationToken token)
        {
            using (Socket socket = new Socket(SocketType.Stream, ProtocolType.Tcp)) await socket.ConnectAsync(addresses, port, token).ConfigureAwait(false);
        }
    }
}

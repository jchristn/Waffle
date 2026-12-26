namespace Waffle.Subjects.Api
{
    using System;
    using System.Net.Http;
    using System.Net.Sockets;

    /// <summary>
    /// Tells a host that cannot be reached from a connection that failed for another reason. Thread safe (stateless).
    /// </summary>
    internal static class ConnectionFailure
    {
        /// <summary>
        /// Whether no connection could be opened, because nothing listens or the host is not known or not reachable.
        /// </summary>
        /// <param name="exception">Exception. Not null.</param>
        /// <returns>True when so.</returns>
        internal static bool IsUnreachable(Exception exception)
        {
            ArgumentNullException.ThrowIfNull(exception);
            for (Exception? ex = exception; ex != null; ex = ex.InnerException)
            {
                if (ex is HttpRequestException http && http.HttpRequestError == HttpRequestError.NameResolutionError) return true;
                if (ex is SocketException socket) return IsUnreachable(socket.SocketErrorCode);
            }
            return false;
        }

        private static bool IsUnreachable(SocketError error)
        {
            switch (error)
            {
                case SocketError.ConnectionRefused:
                case SocketError.HostNotFound:
                case SocketError.TryAgain:
                case SocketError.NoData:
                case SocketError.HostUnreachable:
                case SocketError.HostDown:
                case SocketError.NetworkUnreachable:
                case SocketError.NetworkDown:
                case SocketError.AddressNotAvailable:
                    return true;
                default:
                    return false;
            }
        }
    }
}

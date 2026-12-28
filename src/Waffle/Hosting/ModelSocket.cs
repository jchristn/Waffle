namespace Waffle.Hosting
{
    using System.Net.Sockets;

    /// <summary>
    /// Opens the sockets for requests to models. A model can think for an hour without sending a byte, so a connection that broke
    /// meanwhile, because a computer slept or a network failed, looks like one that is still waiting. These sockets ask the other side
    /// for a sign of life, and a request on a broken connection fails after about a minute and a half and is sent again.
    /// Thread safe.
    /// </summary>
    public static class ModelSocket
    {
        /// <summary>
        /// Seconds of silence before the first question.
        /// </summary>
        public const int IdleSeconds = 30;

        /// <summary>
        /// Seconds between two questions without an answer.
        /// </summary>
        public const int IntervalSeconds = 10;

        /// <summary>
        /// Questions without an answer after which the connection counts as broken.
        /// </summary>
        public const int Probes = 6;

        /// <summary>
        /// Create a TCP socket that is not connected yet.
        /// </summary>
        /// <returns>Socket, which the caller disposes.</returns>
        public static Socket Create()
        {
            Socket ret = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
            try
            {
                ret.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                ret.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveTime, IdleSeconds);
                ret.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveInterval, IntervalSeconds);
                ret.SetSocketOption(SocketOptionLevel.Tcp, SocketOptionName.TcpKeepAliveRetryCount, Probes);
            }
            catch (SocketException)
            {
                // Some systems do not let a program choose the times. The request still works, with the times of the system.
            }
            return ret;
        }
    }
}

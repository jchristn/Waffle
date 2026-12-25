namespace Waffle.Server.Mcp
{
    using System.Threading;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Services;

    /// <summary>
    /// The caller behind one request to the MCP endpoint.
    /// </summary>
    internal sealed class McpCaller
    {
        /// <summary>
        /// Caller.
        /// </summary>
        public Caller Caller { get; }

        /// <summary>
        /// Request it came with.
        /// </summary>
        public RequestInfo Info { get; }

        /// <summary>
        /// Cancelled when the client goes away or the server stops.
        /// </summary>
        public CancellationToken Token { get; }

        /// <summary>
        /// Create a caller.
        /// </summary>
        /// <param name="caller">Caller.</param>
        /// <param name="info">Request it came with.</param>
        /// <param name="token">Cancellation token.</param>
        public McpCaller(Caller caller, RequestInfo info, CancellationToken token)
        {
            Caller = Require.NotNull(caller, nameof(caller));
            Info = Require.NotNull(info, nameof(info));
            Token = token;
        }
    }
}

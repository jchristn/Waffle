namespace Waffle.Server.Core.Services
{
    /// <summary>
    /// Where a call came from, for the audit log.
    /// </summary>
    public sealed class RequestInfo
    {
        /// <summary>
        /// HTTP method, or null for background work.
        /// </summary>
        public string? Method { get; init; }

        /// <summary>
        /// Route template.
        /// </summary>
        public string? Path { get; init; }

        /// <summary>
        /// Caller address.
        /// </summary>
        public string? SourceIp { get; init; }

        /// <summary>
        /// Client name.
        /// </summary>
        public string? UserAgent { get; init; }

        /// <summary>
        /// Request id.
        /// </summary>
        public string? RequestId { get; init; }

        /// <summary>
        /// W3C trace id.
        /// </summary>
        public string? TraceId { get; init; }
    }
}

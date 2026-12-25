namespace Waffle.Server.Mcp
{
    using System.Collections.Generic;
    using Waffle.Server.Core;

    /// <summary>
    /// Answer of the MCP endpoint, to be sent as it is.
    /// </summary>
    internal sealed class McpReply
    {
        /// <summary>
        /// Status code, 100 to 599.
        /// </summary>
        public int Status { get; }

        /// <summary>
        /// Body, which may be empty.
        /// </summary>
        public byte[] Body { get; }

        /// <summary>
        /// Media type, or null without a body.
        /// </summary>
        public string? ContentType { get; }

        /// <summary>
        /// Headers of the protocol, such as the session id.
        /// </summary>
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>();

        /// <summary>
        /// Create an answer.
        /// </summary>
        /// <param name="status">Status code, 100 to 599.</param>
        /// <param name="body">Body.</param>
        /// <param name="contentType">Media type.</param>
        public McpReply(int status, byte[] body, string? contentType)
        {
            Status = Require.Range(status, 100, 599, nameof(status));
            Body = Require.NotNull(body, nameof(body));
            ContentType = contentType;
        }
    }
}

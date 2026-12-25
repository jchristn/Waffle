namespace Test.Shared.Server.Support
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Voltaic.Core;
    using Voltaic.Mcp;
    using Waffle.Server.Core;

    /// <summary>
    /// A real MCP client on the real transport.
    /// </summary>
    public sealed class McpTestClient : IDisposable
    {
        private readonly McpHttpClient _Client = new McpHttpClient();

        /// <summary>
        /// The client of the protocol library.
        /// </summary>
        public McpHttpClient Inner
        {
            get { return _Client; }
        }

        private McpTestClient()
        {
        }

        /// <summary>
        /// Connect with the credentials of a REST client.
        /// </summary>
        /// <param name="caller">Its address and headers are used.</param>
        /// <param name="token">Cancellation token.</param>
        /// <param name="path">Path with a query, when needed.</param>
        /// <returns>Client.</returns>
        public static async Task<McpTestClient> ConnectAsync(ApiClient caller, CancellationToken token, string path = "/mcp")
        {
            ArgumentNullException.ThrowIfNull(caller);
            McpTestClient ret = new McpTestClient();
            foreach (KeyValuePair<string, string> header in caller.Headers) ret._Client.SetRequestHeader(header.Key, header.Value);
            if (await ret._Client.ConnectStreamableAsync(caller.BaseUrl, path, token).ConfigureAwait(false)) return ret;
            ret.Dispose();
            throw new InvalidOperationException("The MCP client could not connect.");
        }

        /// <summary>
        /// Send a request and return its result.
        /// </summary>
        /// <param name="method">Method.</param>
        /// <param name="parameters">Parameters.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        public async Task<JsonElement> RequestAsync(string method, object? parameters, CancellationToken token)
        {
            JsonRpcResponse response = await _Client.CallAsync(method, parameters, 60000, token).ConfigureAwait(false);
            if (response.Error != null) throw new InvalidOperationException(method + ": " + response.Error.Code + " " + response.Error.Message);
            return ServerJson.ToElement(response.Result);
        }

        /// <summary>
        /// Call a tool.
        /// </summary>
        /// <param name="name">Tool.</param>
        /// <param name="arguments">Arguments.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        public async Task<McpToolReply> CallAsync(string name, object? arguments, CancellationToken token)
        {
            while (true)
            {
                JsonElement result = await RequestAsync("tools/call", new { name, arguments = arguments ?? new { } }, token).ConfigureAwait(false);
                if (!IsLimited(result)) return new McpToolReply(name, result);
                await Task.Delay(100, token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Whether the server refused a call because the client makes too many in a second. The protocol library answers this itself, with text only.
        /// </summary>
        /// <param name="result">Result of <c>tools/call</c>.</param>
        /// <returns>True when the call can be repeated later.</returns>
        public static bool IsLimited(JsonElement result)
        {
            return !result.TryGetProperty("structuredContent", out _) && result.GetProperty("content")[0].GetProperty("text").GetString()!.Contains("rate", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// End the session.
        /// </summary>
        public void Dispose()
        {
            _Client.Dispose();
        }
    }
}

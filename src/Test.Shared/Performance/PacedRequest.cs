namespace Test.Shared.Performance
{
    using System;
    using System.Text.Json;

    /// <summary>
    /// A request that PacedModelServer received.
    /// </summary>
    public sealed class PacedRequest
    {
        /// <summary>
        /// Order of arrival, from 0.
        /// </summary>
        public int Index { get; }

        /// <summary>
        /// HTTP method.
        /// </summary>
        public string Method { get; }

        /// <summary>
        /// Path and query.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Header block as received.
        /// </summary>
        public string Headers { get; }

        /// <summary>
        /// Body.
        /// </summary>
        public string Body { get; }

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="index">Order of arrival, at least 0.</param>
        /// <param name="method">Method. Not null.</param>
        /// <param name="path">Path and query. Not null.</param>
        /// <param name="headers">Header block. Not null.</param>
        /// <param name="body">Body. Not null.</param>
        public PacedRequest(int index, string method, string path, string headers, string body)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentNullException.ThrowIfNull(method);
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(headers);
            ArgumentNullException.ThrowIfNull(body);
            Index = index;
            Method = method;
            Path = path;
            Headers = headers;
            Body = body;
        }

        /// <summary>
        /// Whether an OpenAI or Anthropic body asks for a stream.
        /// </summary>
        /// <returns>True when it does.</returns>
        public bool AsksToStream()
        {
            if (Path.Contains(":streamGenerateContent", StringComparison.Ordinal)) return true;
            if (Body.Length < 1) return false;
            using (JsonDocument doc = JsonDocument.Parse(Body))
            {
                JsonElement v;
                return doc.RootElement.TryGetProperty("stream", out v) && v.ValueKind == JsonValueKind.True;
            }
        }
    }
}

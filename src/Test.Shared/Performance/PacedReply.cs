namespace Test.Shared.Performance
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Test.Shared.Hosting;

    /// <summary>
    /// A response with scripted delays. A chunk delay of -1 waits until the client leaves or the server stops.
    /// </summary>
    public sealed class PacedReply
    {
        /// <summary>
        /// HTTP status, 100 to 599.
        /// </summary>
        public int Status { get; }

        /// <summary>
        /// Content type.
        /// </summary>
        public string MediaType { get; }

        /// <summary>
        /// Wait before the response headers, in milliseconds.
        /// </summary>
        public int HeaderDelayMs { get; }

        /// <summary>
        /// Body.
        /// </summary>
        public List<ScriptedChunk> Chunks { get; }

        /// <summary>
        /// Further response headers. Never null.
        /// </summary>
        public Dictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="status">HTTP status, 100 to 599.</param>
        /// <param name="mediaType">Content type. Not null.</param>
        /// <param name="headerDelayMs">Wait before the headers, at least 0.</param>
        /// <param name="chunks">Body. Not null.</param>
        public PacedReply(int status, string mediaType, int headerDelayMs, IEnumerable<ScriptedChunk> chunks)
        {
            ArgumentNullException.ThrowIfNull(mediaType);
            ArgumentNullException.ThrowIfNull(chunks);
            ArgumentOutOfRangeException.ThrowIfLessThan(status, 100);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(status, 599);
            ArgumentOutOfRangeException.ThrowIfNegative(headerDelayMs);
            Status = status;
            MediaType = mediaType;
            HeaderDelayMs = headerDelayMs;
            Chunks = chunks.ToList();
        }

        /// <summary>
        /// A complete JSON response.
        /// </summary>
        /// <param name="status">HTTP status.</param>
        /// <param name="body">JSON. Not null.</param>
        /// <param name="delayMs">Wait before the headers.</param>
        /// <returns>Reply.</returns>
        public static PacedReply Json(int status, string body, int delayMs = 0)
        {
            return new PacedReply(status, "application/json", delayMs, new List<ScriptedChunk> { ScriptedChunk.Text(body) });
        }

        /// <summary>
        /// A provider's complete answer with 1,000 input and 41 output tokens.
        /// </summary>
        /// <param name="provider">openai, anthropic or gemini.</param>
        /// <param name="delayMs">Wait before the headers.</param>
        /// <returns>Reply.</returns>
        public static PacedReply Complete(string provider, int delayMs)
        {
            switch (provider)
            {
                case "openai": return Json(200, "{\"model\":\"m-1\",\"choices\":[{\"finish_reason\":\"length\",\"message\":{\"content\":\"Once upon a time\"}}],\"usage\":{\"prompt_tokens\":1000,\"completion_tokens\":41}}", delayMs);
                case "anthropic": return Json(200, "{\"model\":\"m-1\",\"stop_reason\":\"max_tokens\",\"content\":[{\"type\":\"text\",\"text\":\"Once upon a time\"}],\"usage\":{\"input_tokens\":1000,\"output_tokens\":41}}", delayMs);
                default: return Json(200, "{\"modelVersion\":\"m-1\",\"candidates\":[{\"finishReason\":\"MAX_TOKENS\",\"content\":{\"parts\":[{\"text\":\"Once upon a time\"}]}}],\"usageMetadata\":{\"promptTokenCount\":1000,\"candidatesTokenCount\":41}}", delayMs);
            }
        }

        /// <summary>
        /// A provider's streamed answer with 1,000 input and 41 output tokens.
        /// </summary>
        /// <param name="provider">openai, anthropic or gemini.</param>
        /// <param name="headerMs">Wait before the headers.</param>
        /// <param name="firstMs">Wait from the headers to the first output.</param>
        /// <param name="gapMs">Wait before each further part.</param>
        /// <param name="parts">Output parts, at least 1.</param>
        /// <param name="tailMs">Wait from the last output to the end.</param>
        /// <returns>Reply.</returns>
        public static PacedReply Stream(string provider, int headerMs, int firstMs, int gapMs, int parts, int tailMs)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(parts, 1);
            List<ScriptedChunk> chunks = new List<ScriptedChunk>();
            if (provider == "anthropic") chunks.Add(ScriptedChunk.Text("data: {\"type\":\"message_start\",\"message\":{\"model\":\"m-1\",\"content\":[],\"usage\":{\"input_tokens\":1000,\"output_tokens\":1}}}\n\n"
                + "data: {\"type\":\"content_block_start\",\"index\":0,\"content_block\":{\"type\":\"text\",\"text\":\"\"}}\n\n"));
            for (int i = 0; i < parts; i++)
            {
                string text = "word" + i.ToString(CultureInfo.InvariantCulture) + " ";
                string data = provider == "openai" ? "{\"model\":\"m-1\",\"choices\":[{\"index\":0,\"delta\":{\"content\":\"" + text + "\"}}]}"
                    : provider == "anthropic" ? "{\"type\":\"content_block_delta\",\"index\":0,\"delta\":{\"type\":\"text_delta\",\"text\":\"" + text + "\"}}"
                    : "{\"modelVersion\":\"m-1\",\"candidates\":[{\"content\":{\"role\":\"model\",\"parts\":[{\"text\":\"" + text + "\"}]}}]}";
                chunks.Add(ScriptedChunk.Text("data: " + data + "\n\n", i == 0 ? firstMs : gapMs));
            }
            string end = provider == "openai" ? "data: {\"choices\":[{\"index\":0,\"delta\":{},\"finish_reason\":\"length\"}]}\n\ndata: {\"choices\":[],\"usage\":{\"prompt_tokens\":1000,\"completion_tokens\":41}}\n\ndata: [DONE]\n\n"
                : provider == "anthropic" ? "data: {\"type\":\"message_delta\",\"delta\":{\"stop_reason\":\"max_tokens\"},\"usage\":{\"output_tokens\":41}}\n\ndata: {\"type\":\"message_stop\"}\n\n"
                : "data: {\"candidates\":[{\"finishReason\":\"MAX_TOKENS\"}],\"usageMetadata\":{\"promptTokenCount\":1000,\"candidatesTokenCount\":41}}\n\n";
            chunks.Add(ScriptedChunk.Text(end, tailMs));
            return new PacedReply(200, "text/event-stream", headerMs, chunks);
        }
    }
}

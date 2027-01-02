namespace Test.Shared.Stub
{
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Subjects;

    /// <summary>
    /// What the stub model server sends back.
    /// </summary>
    public class StubReply
    {
        /// <summary>
        /// Assistant text.
        /// </summary>
        public string Content { get; set; } = "";

        /// <summary>
        /// Reasoning in front of the reply, or null. Only Ollama's own API sends it.
        /// </summary>
        public string? Thinking { get; set; } = null;

        /// <summary>
        /// Tool calls.
        /// </summary>
        public List<ToolCall> ToolCalls { get; set; } = new List<ToolCall>();

        /// <summary>
        /// Usage reported; null sends a default of 10 input and 5 output tokens.
        /// </summary>
        public TokenUsage? Usage { get; set; } = null;

        /// <summary>
        /// Served model name; null echoes the requested model.
        /// </summary>
        public string? ServedModel { get; set; } = null;

        /// <summary>
        /// Status code override, for example 429 or 500. Null sends 200.
        /// </summary>
        public int? StatusCode { get; set; } = null;

        /// <summary>
        /// Raw body override, for example malformed JSON.
        /// </summary>
        public string? RawBody { get; set; } = null;

        /// <summary>
        /// Delay before replying, in milliseconds.
        /// </summary>
        public int DelayMs { get; set; } = 0;

        /// <summary>
        /// Retry-After header in seconds, or null.
        /// </summary>
        public int? RetryAfterSeconds { get; set; } = null;

        /// <summary>
        /// Plain text reply.
        /// </summary>
        /// <param name="content">Content.</param>
        /// <returns>Reply.</returns>
        public static StubReply Text(string content)
        {
            return new StubReply { Content = content };
        }
    }
}

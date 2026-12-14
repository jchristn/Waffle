namespace Test.Shared.Stub
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// A request received by the stub model server, normalized across wire formats.
    /// </summary>
    public class StubRequest
    {
        /// <summary>
        /// openai, anthropic or gemini.
        /// </summary>
        public string Provider { get; set; } = "";

        /// <summary>
        /// Request path.
        /// </summary>
        public string Path { get; set; } = "";

        /// <summary>
        /// Raw query string, including the leading question mark when present.
        /// </summary>
        public string Query { get; set; } = "";

        /// <summary>
        /// Model requested.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// System prompt, or null.
        /// </summary>
        public string? System { get; set; } = null;

        /// <summary>
        /// Conversation, excluding the system prompt.
        /// </summary>
        public List<ChatMessage> Messages { get; set; } = new List<ChatMessage>();

        /// <summary>
        /// Tools on offer.
        /// </summary>
        public List<ToolDefinition> Tools { get; set; } = new List<ToolDefinition>();

        /// <summary>
        /// Raw request body.
        /// </summary>
        public string RawBody { get; set; } = "";

        /// <summary>
        /// Request headers (lowercase names).
        /// </summary>
        public Dictionary<string, string> Headers { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Text of the last user message, or empty.
        /// </summary>
        public string LastUserText
        {
            get
            {
                for (int i = Messages.Count - 1; i >= 0; i--)
                    if (Messages[i].Role == MessageRoleEnum.User && !String.IsNullOrEmpty(Messages[i].Content)) return Messages[i].Content;
                return "";
            }
        }
    }
}

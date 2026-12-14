namespace Waffle.Subjects
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// One request to a subject: the conversation so far and the tools on offer.
    /// </summary>
    public class SubjectRequest
    {
        /// <summary>
        /// System prompt, or null.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// Conversation so far, excluding the system prompt.
        /// </summary>
        public List<ChatMessage> Messages { get; set; } = new List<ChatMessage>();

        /// <summary>
        /// Tools on offer. Empty for text cases.
        /// </summary>
        public List<ToolDefinition> Tools { get; set; } = new List<ToolDefinition>();

        /// <summary>
        /// Sampling settings.
        /// </summary>
        public SamplingSettings Sampling { get; set; } = new SamplingSettings();
    }
}

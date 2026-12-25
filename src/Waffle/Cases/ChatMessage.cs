namespace Waffle.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Text.Json.Serialization;

    /// <summary>
    /// One message in a conversation with the subject.
    /// </summary>
    public class ChatMessage
    {
        private string _Content = "";
        private string? _ProviderContent = null;
        private MessageRoleEnum _Role = MessageRoleEnum.User;

        /// <summary>
        /// Author of the message.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public MessageRoleEnum Role
        {
            get { return _Role; }
            set { _Role = Guard.Defined(value); }
        }

        /// <summary>
        /// Text content. Never null; empty for an assistant message that only calls tools.
        /// </summary>
        public string Content
        {
            get { return _Content; }
            set { _Content = value ?? ""; }
        }

        /// <summary>
        /// Tool calls on an assistant message, or null.
        /// </summary>
        public List<ToolCall>? ToolCalls { get; set; }

        /// <summary>
        /// For a tool message, the id of the call it answers.
        /// </summary>
        public string? ToolCallId { get; set; }

        /// <summary>
        /// For a tool message, the tool name.
        /// </summary>
        public string? Name { get; set; }

        /// <summary>
        /// The assistant message exactly as the provider sent it, as a JSON array, when it holds signed reasoning that
        /// has to go back with the next request; otherwise null. Not part of transcripts or reports.
        /// Default null. Blank becomes null.
        /// </summary>
        [JsonIgnore]
        public string? ProviderContent
        {
            get { return _ProviderContent; }
            set { _ProviderContent = String.IsNullOrWhiteSpace(value) ? null : value; }
        }
    }
}

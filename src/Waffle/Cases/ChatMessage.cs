namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// One message in a conversation with the subject.
    /// </summary>
    public class ChatMessage
    {
        private string _Content = "";

        /// <summary>
        /// Author of the message.
        /// </summary>
        public MessageRoleEnum Role { get; set; } = MessageRoleEnum.User;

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
    }
}

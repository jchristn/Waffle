namespace Waffle.Cases
{
    /// <summary>
    /// The author of a chat message.
    /// </summary>
    public enum MessageRoleEnum
    {
        /// <summary>
        /// System prompt.
        /// </summary>
        System,

        /// <summary>
        /// The user.
        /// </summary>
        User,

        /// <summary>
        /// The model under test.
        /// </summary>
        Assistant,

        /// <summary>
        /// A tool result returned to the model.
        /// </summary>
        Tool
    }
}

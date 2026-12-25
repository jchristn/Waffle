namespace Waffle.Subjects
{
    /// <summary>
    /// What a part of a streamed response carries.
    /// </summary>
    public enum StreamPartEnum
    {
        /// <summary>
        /// Nothing the model produced: a ping, metadata or usage.
        /// </summary>
        None,

        /// <summary>
        /// Reasoning.
        /// </summary>
        Reasoning,

        /// <summary>
        /// Answer text.
        /// </summary>
        Text,

        /// <summary>
        /// A tool call or a piece of its arguments.
        /// </summary>
        ToolCall
    }
}

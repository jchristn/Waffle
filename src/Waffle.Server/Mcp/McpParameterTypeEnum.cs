namespace Waffle.Server.Mcp
{
    /// <summary>
    /// Type of a tool parameter.
    /// </summary>
    internal enum McpParameterTypeEnum
    {
        /// <summary>
        /// Text.
        /// </summary>
        Text,

        /// <summary>
        /// A whole number.
        /// </summary>
        Whole,

        /// <summary>
        /// A number.
        /// </summary>
        Number,

        /// <summary>
        /// True or false.
        /// </summary>
        Flag,

        /// <summary>
        /// A time in ISO 8601 format.
        /// </summary>
        Time,

        /// <summary>
        /// A list of texts.
        /// </summary>
        Texts,

        /// <summary>
        /// Names with text values.
        /// </summary>
        Map,

        /// <summary>
        /// A JSON object.
        /// </summary>
        Json
    }
}

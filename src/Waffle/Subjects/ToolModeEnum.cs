namespace Waffle.Subjects
{
    /// <summary>
    /// Tool calling mode for agent dimensions.
    /// </summary>
    public enum ToolModeEnum
    {
        /// <summary>
        /// Use tool calling when the subject supports it.
        /// </summary>
        Auto,

        /// <summary>
        /// Require native tool calling.
        /// </summary>
        Native,

        /// <summary>
        /// Never offer tools; tool cases are not applicable.
        /// </summary>
        Off
    }
}

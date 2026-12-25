namespace Waffle.Subjects
{
    /// <summary>
    /// Whether to ask for a streamed response.
    /// </summary>
    public enum StreamingModeEnum
    {
        /// <summary>
        /// Ask for a complete response.
        /// </summary>
        Off,

        /// <summary>
        /// Stream when the endpoint accepts it, and send the request again without streaming when it refuses.
        /// </summary>
        Auto,

        /// <summary>
        /// Stream. A refusal is an error.
        /// </summary>
        On
    }
}

namespace Waffle.Telemetry
{
    /// <summary>
    /// How private a telemetry field is.
    /// </summary>
    public enum TelemetrySensitivityEnum
    {
        /// <summary>
        /// No private data is expected.
        /// </summary>
        Normal,

        /// <summary>
        /// Names a server. Removed when endpoints are redacted.
        /// </summary>
        Endpoint,

        /// <summary>
        /// Describes the user's computer, for example a folder or command line.
        /// </summary>
        Private,

        /// <summary>
        /// Prompts, replies, tool data, output and file content. Subject to the capture settings.
        /// </summary>
        Content
    }
}

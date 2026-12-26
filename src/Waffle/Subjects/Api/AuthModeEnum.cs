namespace Waffle.Subjects.Api
{
    /// <summary>
    /// How the API key is sent.
    /// </summary>
    public enum AuthModeEnum
    {
        /// <summary>
        /// The provider default: bearer for openai and ollama, x-api-key for anthropic, x-goog-api-key header for gemini.
        /// </summary>
        Default,

        /// <summary>
        /// Authorization: Bearer key.
        /// </summary>
        Bearer,

        /// <summary>
        /// A named header (AuthHeader) carries the key.
        /// </summary>
        Header,

        /// <summary>
        /// A query parameter named key (gemini).
        /// </summary>
        Query,

        /// <summary>
        /// No authentication.
        /// </summary>
        None
    }
}

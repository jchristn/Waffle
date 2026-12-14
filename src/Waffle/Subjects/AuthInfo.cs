namespace Waffle.Subjects
{
    /// <summary>
    /// How a subject authenticates, without the secret.
    /// </summary>
    public class AuthInfo
    {
        /// <summary>
        /// bearer, header, query or none.
        /// </summary>
        public string Mode { get; set; } = "none";

        /// <summary>
        /// Where the secret came from, for example env:OPENAI_API_KEY or literal. Never the value.
        /// </summary>
        public string? Source { get; set; }
    }
}

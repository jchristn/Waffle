namespace Waffle.Subjects
{
    /// <summary>
    /// Token counts for one request or a whole run.
    /// </summary>
    public class TokenUsage
    {
        /// <summary>
        /// Input tokens.
        /// </summary>
        public long InputTokens { get; set; } = 0;

        /// <summary>
        /// Output tokens.
        /// </summary>
        public long OutputTokens { get; set; } = 0;
    }
}

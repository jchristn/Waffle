namespace Waffle.Generators.Summarization
{
    /// <summary>
    /// The id and keywords of a seeded item while a generator builds it.
    /// </summary>
    public class SeededItemHolder
    {
        /// <summary>
        /// Item id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Keywords, any one of which matches.
        /// </summary>
        public string[] Keywords { get; set; } = new string[0];
    }
}

namespace Waffle.Generators.Summarization
{
    /// <summary>
    /// The id and keywords of a seeded item while a generator builds it.
    /// </summary>
    public class SeededItemHolder
    {
        private string _Id = "";
        private string[] _Keywords = new string[0];

        /// <summary>
        /// Item id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Keywords, any one of which matches.
        /// </summary>
        public string[] Keywords
        {
            get { return _Keywords; }
            set { _Keywords = value ?? new string[0]; }
        }
    }
}

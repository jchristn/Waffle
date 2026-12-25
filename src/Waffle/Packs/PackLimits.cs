namespace Waffle.Packs
{
    /// <summary>
    /// Limits that keep a hostile or broken pack from using up memory. They are generous for real packs.
    /// </summary>
    public static class PackLimits
    {
        /// <summary>
        /// Largest manifest, in bytes.
        /// </summary>
        public const int ManifestBytes = 4 * 1024 * 1024;

        /// <summary>
        /// Largest file in a pack, in bytes.
        /// </summary>
        public const long FileBytes = 32L * 1024 * 1024;

        /// <summary>
        /// All files of a pack together, in bytes.
        /// </summary>
        public const long TotalBytes = 128L * 1024 * 1024;

        /// <summary>
        /// Most files in a pack.
        /// </summary>
        public const int Files = 10000;

        /// <summary>
        /// Deepest folder in a pack.
        /// </summary>
        public const int Depth = 32;

        /// <summary>
        /// Most entries in one list of a manifest.
        /// </summary>
        public const int ListItems = 1000;

        /// <summary>
        /// Longest prompt or system prompt, in characters.
        /// </summary>
        public const int PromptChars = 1000000;

        /// <summary>
        /// Longest other text in a manifest, in characters.
        /// </summary>
        public const int TextChars = 100000;

        /// <summary>
        /// Most problems reported for one pack.
        /// </summary>
        public const int Problems = 1000;
    }
}

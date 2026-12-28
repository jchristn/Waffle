namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes of <c>lineEnding</c> of a file of a pack.
    /// </summary>
    public static class PackLineEndings
    {
        /// <summary>
        /// The file has no line ending.
        /// </summary>
        public const string None = "noLines";

        /// <summary>
        /// Every line ends with a line feed.
        /// </summary>
        public const string Lf = "lf";

        /// <summary>
        /// Every line ends with a carriage return and a line feed.
        /// </summary>
        public const string Crlf = "crlf";

        /// <summary>
        /// Lines end in different ways.
        /// </summary>
        public const string Mixed = "mixedLines";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { None, Lf, Crlf, Mixed }.AsReadOnly();
    }
}

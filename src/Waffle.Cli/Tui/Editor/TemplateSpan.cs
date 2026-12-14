namespace Waffle.Cli.Tui.Editor
{
    using System;

    /// <summary>
    /// Where one template object sits in a suite file's text.
    /// </summary>
    public class TemplateSpan
    {
        /// <summary>
        /// Index of the template in the file's templates array.
        /// </summary>
        public int Index { get; set; } = 0;

        /// <summary>
        /// Template id, or an empty string when the object has no string id.
        /// </summary>
        public string Id { get; set; } = "";

        /// <summary>
        /// Character offset of the opening brace.
        /// </summary>
        public int Start { get; set; } = 0;

        /// <summary>
        /// Character offset just after the closing brace.
        /// </summary>
        public int End { get; set; } = 0;

        /// <summary>
        /// Character offset of the id string's opening quote, or -1.
        /// </summary>
        public int IdStart { get; set; } = -1;

        /// <summary>
        /// Character offset just after the id string's closing quote, or -1.
        /// </summary>
        public int IdEnd { get; set; } = -1;

        /// <summary>
        /// The whitespace before the opening brace on its line (the template's indentation).
        /// </summary>
        public string Indent { get; set; } = "";
    }
}

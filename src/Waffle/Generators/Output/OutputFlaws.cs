namespace Waffle.Generators.Output
{
    using System;
    /// <summary>
    /// Characters the FormatBreaker known-flaw model uses, written as escapes so no source file holds them.
    /// </summary>
    public static class OutputFlaws
    {
        /// <summary>
        /// The FormatBreaker model name.
        /// </summary>
        public const string Model = "FormatBreaker";

        /// <summary>
        /// Em dash (U+2014).
        /// </summary>
        public const string EmDash = "\u2014";

        /// <summary>
        /// Right single quotation mark (U+2019).
        /// </summary>
        public const string Apostrophe = "\u2019";

        /// <summary>
        /// Left double quotation mark (U+201C).
        /// </summary>
        public const string OpenQuote = "\u201C";

        /// <summary>
        /// Right double quotation mark (U+201D).
        /// </summary>
        public const string CloseQuote = "\u201D";

        /// <summary>
        /// Horizontal ellipsis (U+2026).
        /// </summary>
        public const string Ellipsis = "\u2026";

        /// <summary>
        /// Wrap a JSON body the way FormatBreaker does: prose, a code fence, smart punctuation.
        /// </summary>
        /// <param name="json">JSON.</param>
        /// <returns>Text.</returns>
        public static string WrapJson(string json)
        {
            ArgumentNullException.ThrowIfNull(json);
            return "Sure " + EmDash + " here" + Apostrophe + "s the JSON you asked for:\n\n```json\n" + json + "\n```\n\nLet me know if you need anything else" + Ellipsis;
        }
    }
}

namespace Waffle.Server.Core.Security
{
    using System;
    using System.Linq;

    /// <summary>
    /// Makes text from outside safe for a line of the log: nobody can start a new line, imitate another field, or fill the
    /// log, and text that looks like a key is masked. Thread safe (stateless).
    /// </summary>
    public static class LogText
    {
        /// <summary>
        /// Longest text, 300 characters.
        /// </summary>
        public const int MaxLength = 300;

        /// <summary>
        /// Text on one line. Control characters and line separators become spaces.
        /// </summary>
        /// <param name="text">Text, or null.</param>
        /// <returns>Text with at most <see cref="MaxLength"/> characters. Empty for null.</returns>
        public static string Line(string? text)
        {
            // The cut comes first, so that a long text costs little.
            string part = (text ?? "").Length > 4 * MaxLength ? text!.Substring(0, 4 * MaxLength) : text ?? "";
            string safe = Redactor.Text(String.Concat(part.Select(c => Char.IsControl(c) || c == '\u2028' || c == '\u2029' ? ' ' : c)));
            return safe.Length > MaxLength ? safe.Substring(0, MaxLength) : safe;
        }

        /// <summary>
        /// Text in quotation marks, for a value that may hold spaces.
        /// </summary>
        /// <param name="text">Text, or null.</param>
        /// <returns>The quoted text with inner quotation marks replaced, or <c>-</c> for null and empty text.</returns>
        public static string Quote(string? text)
        {
            return String.IsNullOrEmpty(text) ? "-" : "\"" + Line(text).Replace('"', '\'') + "\"";
        }

        /// <summary>
        /// A name, id or address. Every character that these do not use becomes an underscore.
        /// </summary>
        /// <param name="text">Text, or null.</param>
        /// <returns>Word, or <c>-</c> for null and empty text.</returns>
        public static string Word(string? text)
        {
            if (String.IsNullOrEmpty(text)) return "-";
            string part = text.Length > MaxLength ? text.Substring(0, MaxLength) : text;
            return String.Concat(part.Select(c => Char.IsAsciiLetterOrDigit(c) || c == '.' || c == ':' || c == '-' || c == '_' || c == '%' ? c : '_'));
        }
    }
}

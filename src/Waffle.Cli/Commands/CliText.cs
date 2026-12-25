namespace Waffle.Cli.Commands
{
    using System;

    /// <summary>
    /// Small text helpers for CLI messages. Thread safe (stateless).
    /// </summary>
    public static class CliText
    {
        /// <summary>
        /// The message of an argument exception without the " (Parameter 'name')" suffix .NET appends.
        /// </summary>
        /// <param name="e">Exception.</param>
        /// <returns>Message.</returns>
        public static string WithoutParameterName(ArgumentException e)
        {
            ArgumentNullException.ThrowIfNull(e);
            string message = e.Message;
            if (!String.IsNullOrEmpty(e.ParamName))
            {
                string suffix = " (Parameter '" + e.ParamName + "')";
                if (message.EndsWith(suffix, StringComparison.Ordinal)) message = message.Substring(0, message.Length - suffix.Length);
            }
            return message;
        }

        /// <summary>
        /// The message with its first letter in upper case (options such as --model are left alone).
        /// </summary>
        /// <param name="message">Message.</param>
        /// <returns>Message.</returns>
        public static string Sentence(string message)
        {
            CliGuard.NotNull(message, nameof(message));
            if (message.Length < 1 || !Char.IsLower(message[0])) return message;
            return Char.ToUpperInvariant(message[0]) + message.Substring(1);
        }

        /// <summary>
        /// Make text from a file safe to print: control characters and direction overrides could hide part of a command from
        /// the person who is asked to allow it. Line breaks become spaces.
        /// </summary>
        /// <param name="text">Text, or null.</param>
        /// <returns>One printable line.</returns>
        public static string Printable(string? text)
        {
            if (String.IsNullOrEmpty(text)) return "";
            char[] chars = text.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (c == '\n' || c == '\r' || c == '\t') chars[i] = ' ';
                else if (Char.IsControl(c) || Char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format) chars[i] = '?';
            }
            return new string(chars);
        }
    }
}

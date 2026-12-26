namespace Waffle.Cli.Commands
{
    using System;
    using System.Linq;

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
        /// A word of a command line, quoted for the shell of this system when it needs that.
        /// </summary>
        /// <param name="word">Word. Not null.</param>
        /// <returns>Text to paste.</returns>
        /// <exception cref="ArgumentNullException">word is null.</exception>
        public static string Quote(string word)
        {
            ArgumentNullException.ThrowIfNull(word);
            string plain = OperatingSystem.IsWindows() ? "-_./:=,+@\\~" : "-_./:=,+@";
            if (word.Length > 0 && word.All(c => Char.IsLetterOrDigit(c) || plain.Contains(c, StringComparison.Ordinal))) return word;
            return OperatingSystem.IsWindows() ? "\"" + word + "\"" : "'" + word.Replace("'", "'\\''", StringComparison.Ordinal) + "'";
        }

        /// <summary>
        /// An amount in US dollars. An amount that would round to zero says so.
        /// </summary>
        /// <param name="usd">Amount. Any value is valid.</param>
        /// <returns>Text such as $1.25, $0.0042 or less than $0.0001.</returns>
        public static string Usd(decimal usd)
        {
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            if (usd > 0 && usd < 0.0001m) return "less than $0.0001";
            return "$" + usd.ToString(usd > 0 && usd < 0.1m ? "0.00##" : "0.00", c);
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

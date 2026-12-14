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
            if (String.IsNullOrEmpty(message) || !Char.IsLower(message[0])) return message;
            return Char.ToUpperInvariant(message[0]) + message.Substring(1);
        }
    }
}

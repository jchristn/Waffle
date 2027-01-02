namespace Waffle.Subjects.ToolServer
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Maps the names of tools as a harness shows them, for example mcp__casetools__read_file, back to those of the case.
    /// Thread safe (stateless).
    /// </summary>
    internal static class ToolServerNames
    {
        // Longer forms first, because they contain the shorter ones.
        private static readonly string[] _Prefixes = new string[] { "mcp__", "mcp_", "" }
            .SelectMany(before => new string[] { "__", "_", ".", "/", ":" }.Select(after => before + ToolServerEndpoint.ServerName + after)).ToArray();

        /// <summary>
        /// The name of a tool without the prefix of a harness. A name that the case does not know stays as it is.
        /// </summary>
        /// <param name="name">Name. Not null.</param>
        /// <param name="known">Names of the case. Not null.</param>
        /// <returns>Name.</returns>
        internal static string Plain(string name, IReadOnlyCollection<string> known)
        {
            ArgumentNullException.ThrowIfNull(name);
            ArgumentNullException.ThrowIfNull(known);
            if (known.Contains(name)) return name;
            foreach (string prefix in _Prefixes)
                if (name.StartsWith(prefix, StringComparison.Ordinal) && known.Contains(name.Substring(prefix.Length))) return name.Substring(prefix.Length);
            return name;
        }

        /// <summary>
        /// A text in which the tools have the names of the case.
        /// </summary>
        /// <param name="text">Text. Not null.</param>
        /// <param name="known">Names of the case. Not null.</param>
        /// <returns>Text.</returns>
        internal static string PlainText(string text, IReadOnlyCollection<string> known)
        {
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(known);
            if (!text.Contains(ToolServerEndpoint.ServerName, StringComparison.Ordinal)) return text;
            foreach (string prefix in _Prefixes)
                foreach (string name in known) text = text.Replace(prefix + name, name, StringComparison.Ordinal);
            return text;
        }
    }
}

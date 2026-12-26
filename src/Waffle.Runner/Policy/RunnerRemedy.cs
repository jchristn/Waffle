namespace Waffle.Runner.Policy
{
    using System;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// The commands that change what a runner allows, as a person can paste them into a shell of the computer with the runner.
    /// Names come from the other side of the link, so a name is repeated only when no shell can read more in it than a name.
    /// Thread safe (stateless).
    /// </summary>
    public static class RunnerRemedy
    {
        private const string _Allow = "waffle runner allow ";

        /// <summary>
        /// The command that allows a harness.
        /// </summary>
        /// <param name="name">Name of the harness, or null.</param>
        /// <returns>Command.</returns>
        public static string Harness(string? name)
        {
            return _Allow + "harness " + Argument(name, "<name>");
        }

        /// <summary>
        /// The command that defines a command. Only the owner of the computer knows the file.
        /// </summary>
        /// <param name="name">Name of the command, or null.</param>
        /// <returns>Command.</returns>
        public static string Command(string? name)
        {
            return _Allow + "command " + Argument(name, "<name>") + " --command <file>";
        }

        /// <summary>
        /// The command that allows a pack. Only the owner of the computer knows the folder.
        /// </summary>
        /// <returns>Command.</returns>
        public static string Pack()
        {
            return _Allow + "pack <folder>";
        }

        /// <summary>
        /// The command that allows an endpoint.
        /// </summary>
        /// <param name="host">Host with an optional port, or null.</param>
        /// <returns>Command.</returns>
        public static string Endpoint(string? host)
        {
            return _Allow + "endpoint " + Argument(host, "<host>");
        }

        /// <summary>
        /// The command that allows a key for a host.
        /// </summary>
        /// <param name="variable">Name of the variable, or null.</param>
        /// <param name="host">Host with an optional port, or null.</param>
        /// <returns>Command.</returns>
        public static string Key(string? variable, string? host)
        {
            return _Allow + "key " + Argument(variable, "<NAME>") + " --host " + Argument(host, "<host>");
        }

        /// <summary>
        /// Host of an address as the policy writes it, with the port when it is not the usual one.
        /// </summary>
        /// <param name="address">Absolute address, or null.</param>
        /// <returns>Host, or null when the text is no address.</returns>
        public static string? Host(string? address)
        {
            Uri? uri;
            if (!Uri.TryCreate(address, UriKind.Absolute, out uri) || uri.Host.Length < 1) return null;
            return uri.Host + (uri.IsDefaultPort ? "" : ":" + uri.Port.ToString(CultureInfo.InvariantCulture));
        }

        // Double quotes mean the same in the shells of macOS, Linux and Windows, as long as nothing inside is special in one of
        // them. A name with any other character is left out, not escaped, because the rules for that differ.
        private static string Argument(string? value, string placeholder)
        {
            if (String.IsNullOrWhiteSpace(value) || value.StartsWith('-') || value != value.Trim()) return placeholder;
            if (value.All(c => Char.IsAsciiLetterOrDigit(c) || "-_.:".Contains(c, StringComparison.Ordinal))) return value;
            return value.All(c => Char.IsLetterOrDigit(c) || " -_.:,+=@/#()[]".Contains(c, StringComparison.Ordinal)) ? "\"" + value + "\"" : placeholder;
        }
    }
}

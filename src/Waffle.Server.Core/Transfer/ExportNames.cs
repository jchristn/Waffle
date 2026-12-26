namespace Waffle.Server.Core.Transfer
{
    using System;
    using System.Linq;

    /// <summary>
    /// File names made from the names that people gave to runs and comparisons.
    /// </summary>
    public static class ExportNames
    {
        private const int _MaxLength = 100;

        // Windows keeps these names for devices, whatever the extension is.
        private static readonly string[] _Devices = new string[] { "CON", "PRN", "AUX", "NUL" };

        /// <summary>
        /// A name that every file system accepts and that cannot lead to another folder: letters, digits, <c>-</c>, <c>_</c> and
        /// <c>.</c>, at most 100 characters, without an extension.
        /// </summary>
        /// <param name="name">Name. Any text, also empty. Not null.</param>
        /// <param name="standard">Name to use when nothing is left. Not blank.</param>
        /// <returns>Name.</returns>
        /// <exception cref="ArgumentNullException">The name is null.</exception>
        /// <exception cref="ArgumentException">The standard name is blank.</exception>
        public static string From(string name, string standard)
        {
            Require.NotNull(name, nameof(name));
            Require.NotBlank(standard, nameof(standard));
            string ret = String.Concat(name.Select(c => Char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' ? c : '-')).Trim('-', '.');
            if (ret.Length > _MaxLength) ret = ret.Substring(0, _MaxLength).TrimEnd('-', '.');
            if (ret.Length < 1) return standard;
            string first = ret.Split('.')[0].ToUpperInvariant();
            bool device = _Devices.Contains(first) || (first.Length == 4 && (first.StartsWith("COM", StringComparison.Ordinal) || first.StartsWith("LPT", StringComparison.Ordinal)) && Char.IsAsciiDigit(first[3]));
            return device ? standard + "-" + ret : ret;
        }
    }
}

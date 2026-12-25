namespace Waffle.Runner.Security
{
    using System;
    using System.IO;
    using Waffle.Exceptions;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Looks up keys by variable name: first in the environment of the process, then in the owner-only file keys.env of the
    /// runner folder, which serves a background service that has no shell environment. The file has NAME=value lines; lines
    /// that start with # are comments. Thread safe.
    /// </summary>
    public class RunnerEnvironment
    {
        private readonly string _File;
        private readonly Func<string, string?> _Lookup;

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="folder">Runner folder. Not empty.</param>
        /// <param name="lookup">Environment lookup, for example Environment.GetEnvironmentVariable. Not null.</param>
        /// <exception cref="ArgumentException">Folder is empty.</exception>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public RunnerEnvironment(string folder, Func<string, string?> lookup)
        {
            _File = Path.Combine(RunnerGuard.Text(folder, 4096, nameof(folder)), "keys.env");
            _Lookup = RunnerGuard.NotNull(lookup, nameof(lookup));
        }

        /// <summary>
        /// Value of a variable.
        /// </summary>
        /// <param name="name">Variable name. Not null.</param>
        /// <returns>The value, or null when it is not set anywhere.</returns>
        /// <exception cref="ArgumentNullException">Name is null.</exception>
        /// <exception cref="WaffleConfigurationException">Other users can read keys.env.</exception>
        public string? Get(string name)
        {
            ArgumentNullException.ThrowIfNull(name);
            string? value = _Lookup(name);
            if (!String.IsNullOrEmpty(value) || !File.Exists(_File)) return value;
            if (!RunnerFiles.IsPrivate(_File)) throw new WaffleConfigurationException("Other users can read " + _File + ". Run: chmod 600 \"" + _File + "\"");
            foreach (string line in File.ReadAllLines(_File))
            {
                string text = line.Trim();
                int at = text.IndexOf('=');
                if (at > 0 && text[0] != '#' && String.Equals(text.Substring(0, at).TrimEnd(), name, StringComparison.Ordinal)) return text.Substring(at + 1).Trim();
            }
            return null;
        }
    }
}

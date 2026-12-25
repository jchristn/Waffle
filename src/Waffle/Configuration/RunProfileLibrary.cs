namespace Waffle.Configuration
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;

    /// <summary>
    /// The run profiles that ship with Waffle (the run-profiles folder), embedded in the library. Thread safe.
    /// </summary>
    public static class RunProfileLibrary
    {
        private const string _Prefix = "waffle-run-profiles/";

        /// <summary>
        /// Names in alphabetical order: packs, performance, quick, standard and thorough.
        /// </summary>
        public static IReadOnlyList<string> Names
        {
            get
            {
                return typeof(RunProfileLibrary).Assembly.GetManifestResourceNames()
                    .Where(n => n.StartsWith(_Prefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal))
                    .Select(n => n.Substring(_Prefix.Length, n.Length - _Prefix.Length - 5)).OrderBy(n => n, StringComparer.Ordinal).ToList();
            }
        }

        /// <summary>
        /// The JSON text of a shipped profile.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Text, or null when there is no such profile.</returns>
        public static string? Text(string? name)
        {
            if (name == null || !Names.Contains(name, StringComparer.Ordinal)) return null;
            using (Stream stream = typeof(RunProfileLibrary).Assembly.GetManifestResourceStream(_Prefix + name + ".json")!)
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8)) return reader.ReadToEnd();
        }

        /// <summary>
        /// A new copy of a shipped profile.
        /// </summary>
        /// <param name="name">Name.</param>
        /// <returns>Profile, or null when there is no such profile.</returns>
        public static RunProfile? Get(string? name)
        {
            string? text = Text(name);
            return text == null ? null : RunProfileJson.Parse(text);
        }
    }
}

namespace Waffle.Subjects.Harness
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Runtime.InteropServices;

    /// <summary>
    /// Finds executables on PATH, honoring PATHEXT on Windows. Thread safe (stateless).
    /// </summary>
    public static class HarnessLocator
    {
        /// <summary>
        /// Find an executable. A name containing a directory separator is checked as a path.
        /// </summary>
        /// <param name="executable">Executable name or path.</param>
        /// <returns>Full path, or null when not found.</returns>
        public static string? FindOnPath(string? executable)
        {
            if (String.IsNullOrWhiteSpace(executable)) return null;
            List<string> extensions = new List<string> { "" };
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                string pathext = Environment.GetEnvironmentVariable("PATHEXT") ?? ".COM;.EXE;.BAT;.CMD";
                foreach (string ext in pathext.Split(';', StringSplitOptions.RemoveEmptyEntries)) extensions.Add(ext.ToLowerInvariant());
            }

            if (executable.Contains(Path.DirectorySeparatorChar) || executable.Contains(Path.AltDirectorySeparatorChar) || Path.IsPathRooted(executable))
            {
                foreach (string ext in extensions)
                {
                    string candidate = executable + ext;
                    if (File.Exists(candidate)) return Path.GetFullPath(candidate);
                }
                return null;
            }

            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                foreach (string ext in extensions)
                {
                    try
                    {
                        string candidate = Path.Combine(dir.Trim('"'), executable + ext);
                        if (File.Exists(candidate)) return candidate;
                    }
                    catch (ArgumentException)
                    {
                        // Invalid PATH entry; skip it.
                    }
                }
            }
            return null;
        }
    }
}

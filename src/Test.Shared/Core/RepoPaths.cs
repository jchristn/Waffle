namespace Test.Shared.Core
{
    using System;
    using System.IO;

    /// <summary>
    /// Locates the repository root from the test binary.
    /// </summary>
    public static class RepoPaths
    {
        /// <summary>
        /// The repository root (the folder that holds src/Waffle.sln), or null when not found (for example a native
        /// binary copied elsewhere).
        /// </summary>
        /// <returns>Path or null.</returns>
        public static string? FindRoot()
        {
            string? dir = AppContext.BaseDirectory;
            while (!String.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "src", "Waffle.sln"))) return dir;
                dir = Path.GetDirectoryName(dir);
            }
            dir = Directory.GetCurrentDirectory();
            while (!String.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "src", "Waffle.sln"))) return dir;
                dir = Path.GetDirectoryName(dir);
            }
            return null;
        }
    }
}

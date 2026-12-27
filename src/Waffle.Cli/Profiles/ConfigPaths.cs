namespace Waffle.Cli.Profiles
{
    using System;
    using System.IO;

    /// <summary>
    /// Default location of the CLI's config files. Thread safe (stateless).
    /// </summary>
    public static class ConfigPaths
    {
        /// <summary>
        /// The default config folder: %APPDATA%\waffle on Windows, $XDG_CONFIG_HOME/waffle or ~/.config/waffle elsewhere.
        /// </summary>
        /// <returns>Folder path.</returns>
        public static string DefaultDirectory()
        {
            if (OperatingSystem.IsWindows())
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "waffle");
            string? xdg = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (!String.IsNullOrEmpty(xdg)) return Path.Combine(xdg, "waffle");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config", "waffle");
        }

        /// <summary>
        /// Folder for files that can be downloaded again.
        /// </summary>
        /// <param name="environment">Reads an environment variable. Not null.</param>
        /// <param name="name">Name of the part. Not empty.</param>
        /// <returns>Path in the user's cache folder.</returns>
        public static string DefaultCacheDirectory(Func<string, string?> environment, string name)
        {
            CliGuard.NotNull(environment, nameof(environment));
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            if (OperatingSystem.IsWindows()) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "waffle", name);
            string? xdg = environment("XDG_CACHE_HOME");
            if (!String.IsNullOrEmpty(xdg)) return Path.Combine(xdg, "waffle", name);
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "waffle", name);
        }
    }
}

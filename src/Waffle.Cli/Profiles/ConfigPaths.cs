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
    }
}

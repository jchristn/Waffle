namespace Waffle.Server
{
    using System.Collections.Generic;
    using SyslogLogging;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Creates the log.
    /// </summary>
    public static class LogFactory
    {
        /// <summary>
        /// Create the log.
        /// </summary>
        /// <param name="settings">Settings.</param>
        /// <returns>Log. The caller disposes it.</returns>
        public static LoggingModule Create(Core.Settings.LoggingSettings settings)
        {
            Require.NotNull(settings, nameof(settings));
            List<SyslogServer> servers = new List<SyslogServer>();
            if (settings.SyslogHost != null) servers.Add(new SyslogServer(settings.SyslogHost, settings.SyslogPort));
            LoggingModule ret = servers.Count > 0 ? new LoggingModule(servers, settings.Console) : new LoggingModule();
            // Without this the module writes nothing when the output is a pipe or a file, as in a container.
            ret.Settings.DetectConsole = false;
            ret.Settings.EnableConsole = settings.Console;
            ret.Settings.EnableColors = false;
            ret.Settings.UseUtcTime = true;
            ret.Settings.MinimumSeverity = Level(settings.Level);
            if (settings.Filename != null)
            {
                string? folder = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(settings.Filename));
                if (folder != null) System.IO.Directory.CreateDirectory(folder);
                ret.Settings.LogFilename = settings.Filename;
                ret.Settings.FileLogging = FileLoggingMode.FileWithDate;
                ret.Settings.LogRetentionDays = settings.RetentionDays;
            }
            return ret;
        }

        /// <summary>
        /// Lowest severity for a level.
        /// </summary>
        /// <param name="level"><c>debug</c>, <c>info</c>, <c>warn</c> or <c>error</c>.</param>
        /// <returns>Severity.</returns>
        public static Severity Level(string level)
        {
            Require.NotNull(level, nameof(level));
            return level == "debug" ? Severity.Debug : level == "warn" ? Severity.Warn : level == "error" ? Severity.Error : Severity.Info;
        }
    }
}

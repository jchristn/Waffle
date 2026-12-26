namespace Waffle.Runner.Service
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security;
    using System.Text;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// Makes the file that describes the service to the operating system.
    /// </summary>
    public static class RunnerServiceFile
    {
        /// <summary>
        /// Name of the launchd agent.
        /// </summary>
        public const string LaunchdLabel = "eval.waffle.runner";

        /// <summary>
        /// Name of the systemd unit.
        /// </summary>
        public const string SystemdUnit = "waffle-runner.service";

        /// <summary>
        /// Name of the scheduled task.
        /// </summary>
        public const string TaskName = "WaffleRunner";

        private static readonly char[] _RefusedBySystemd = new char[] { '"', '\'', '\\' };

        /// <summary>
        /// Where the file goes.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="options">Options. Not null.</param>
        /// <returns>Path.</returns>
        /// <exception cref="ArgumentException">An option is missing.</exception>
        public static string PathFor(RunnerServiceKindEnum kind, RunnerServiceOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            RunnerGuard.Defined(kind, nameof(kind));
            options.Validate(kind);
            switch (kind)
            {
                case RunnerServiceKindEnum.Launchd: return Below(options.HomeFolder, "Library/LaunchAgents/" + LaunchdLabel + ".plist");
                case RunnerServiceKindEnum.Systemd: return Below(options.HomeFolder, ".config/systemd/user/" + SystemdUnit);
                default: return Path.Combine(options.RunnerFolder, TaskName + ".xml");
            }
        }

        /// <summary>
        /// Make the text of the file.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <param name="options">Options. Not null.</param>
        /// <returns>Text.</returns>
        /// <exception cref="ArgumentException">An option is missing.</exception>
        public static string Render(RunnerServiceKindEnum kind, RunnerServiceOptions options)
        {
            ArgumentNullException.ThrowIfNull(options);
            RunnerGuard.Defined(kind, nameof(kind));
            options.Validate(kind);
            switch (kind)
            {
                case RunnerServiceKindEnum.Launchd: return Launchd(options);
                case RunnerServiceKindEnum.Systemd: return Systemd(options);
                default: return Task(options);
            }
        }

        /// <summary>
        /// Encoding of the file.
        /// </summary>
        /// <param name="kind">Kind.</param>
        /// <returns>UTF-16 for the task scheduler, which expects it, and UTF-8 for the others.</returns>
        public static Encoding EncodingFor(RunnerServiceKindEnum kind)
        {
            return RunnerGuard.Defined(kind, nameof(kind)) == RunnerServiceKindEnum.TaskScheduler ? Encoding.Unicode : new UTF8Encoding(false);
        }

        private static string Launchd(RunnerServiceOptions o)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
            sb.Append("<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n");
            sb.Append("<plist version=\"1.0\">\n<dict>\n");
            sb.Append("    <key>Label</key>\n    <string>" + LaunchdLabel + "</string>\n");
            sb.Append("    <key>ProgramArguments</key>\n    <array>\n");
            sb.Append("        <string>" + Xml(o.Executable) + "</string>\n");
            foreach (string a in o.Arguments) sb.Append("        <string>" + Xml(a) + "</string>\n");
            sb.Append("    </array>\n");
            sb.Append("    <key>EnvironmentVariables</key>\n    <dict>\n");
            foreach (KeyValuePair<string, string> p in o.Environment.OrderBy(p => p.Key, StringComparer.Ordinal))
                sb.Append("        <key>" + Xml(p.Key) + "</key>\n        <string>" + Xml(p.Value) + "</string>\n");
            sb.Append("    </dict>\n");
            sb.Append("    <key>WorkingDirectory</key>\n    <string>" + Xml(o.HomeFolder) + "</string>\n");
            sb.Append("    <key>RunAtLoad</key>\n    <true/>\n");
            // Not without a credential: a runner that was revoked stops, and starts again once it is enrolled.
            sb.Append("    <key>KeepAlive</key>\n    <dict>\n        <key>PathState</key>\n        <dict>\n            <key>" + Xml(o.RunnerFolder.TrimEnd('/') + "/credential.json") + "</key>\n            <true/>\n        </dict>\n    </dict>\n");
            sb.Append("    <key>ThrottleInterval</key>\n    <integer>10</integer>\n");
            // Longer than the 30 seconds that the runner gives its work to stop.
            sb.Append("    <key>ExitTimeOut</key>\n    <integer>45</integer>\n");
            sb.Append("    <key>StandardOutPath</key>\n    <string>/dev/null</string>\n");
            sb.Append("    <key>StandardErrorPath</key>\n    <string>" + Xml(Below(o.RunnerFolder, "service-errors.log")) + "</string>\n");
            sb.Append("</dict>\n</plist>\n");
            return sb.ToString();
        }

        private static string Systemd(RunnerServiceOptions o)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("[Unit]\nDescription=Waffle runner\nStartLimitIntervalSec=0\n");
            // Not without a credential: a runner that was revoked stops, and starts again once it is enrolled.
            sb.Append("ConditionPathExists=" + UnitPath(o.RunnerFolder.TrimEnd('/') + "/credential.json") + "\n\n[Service]\nType=exec\n");
            sb.Append("ExecStart=" + Program(o.Executable) + String.Concat(o.Arguments.Select(a => " " + Unit(a, true))) + "\n");
            foreach (KeyValuePair<string, string> p in o.Environment.OrderBy(p => p.Key, StringComparer.Ordinal)) sb.Append("Environment=" + Unit(p.Key + "=" + p.Value, false) + "\n");
            sb.Append("Restart=always\nRestartSec=10\n");
            // The runner stops its own children, so only it gets the first signal.
            sb.Append("KillMode=mixed\nTimeoutStopSec=45\nUMask=0077\n\n[Install]\nWantedBy=default.target\n");
            return sb.ToString();
        }

        private static string Task(RunnerServiceOptions o)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n");
            sb.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n");
            sb.Append("  <RegistrationInfo>\r\n    <Description>Waffle runner</Description>\r\n  </RegistrationInfo>\r\n");
            sb.Append("  <Triggers>\r\n    <LogonTrigger>\r\n      <Enabled>true</Enabled>\r\n      <UserId>" + Xml(o.User) + "</UserId>\r\n    </LogonTrigger>\r\n  </Triggers>\r\n");
            sb.Append("  <Principals>\r\n    <Principal id=\"Author\">\r\n      <UserId>" + Xml(o.User) + "</UserId>\r\n      <LogonType>InteractiveToken</LogonType>\r\n      <RunLevel>LeastPrivilege</RunLevel>\r\n    </Principal>\r\n  </Principals>\r\n");
            sb.Append("  <Settings>\r\n    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n");
            sb.Append("    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n    <RestartOnFailure>\r\n      <Interval>PT1M</Interval>\r\n      <Count>999</Count>\r\n    </RestartOnFailure>\r\n  </Settings>\r\n");
            sb.Append("  <Actions Context=\"Author\">\r\n    <Exec>\r\n      <Command>" + Xml(o.Executable) + "</Command>\r\n");
            sb.Append("      <Arguments>" + Xml(String.Join(" ", o.Arguments.Select(WindowsArgument))) + "</Arguments>\r\n");
            sb.Append("      <WorkingDirectory>" + Xml(o.HomeFolder) + "</WorkingDirectory>\r\n    </Exec>\r\n  </Actions>\r\n</Task>\r\n");
            return sb.ToString();
        }

        private static string Xml(string text)
        {
            return SecurityElement.Escape(text) ?? "";
        }

        private static string Below(string folder, string path)
        {
            // These systems separate with a slash, whatever the system is that makes the file.
            return folder.TrimEnd('/') + "/" + path;
        }

        private static string Program(string path)
        {
            // systemd refuses a program whose path has a quote or a backslash, however it is written, but takes them in an
            // argument. exec replaces the shell, so the runner keeps the process id, the signals and the exit code.
            if (path.IndexOfAny(_RefusedBySystemd) < 0) return Unit(path, false);
            return "/bin/sh -c " + Unit("exec \"$0\" \"$@\"", true) + " " + Unit(path, true);
        }

        private static string Unit(string text, bool command)
        {
            // Percent signs start specifiers everywhere. Dollar signs start variables only in the arguments of ExecStart, not in
            // the path of its program, where a doubled one would be part of the name.
            string ret = text.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal).Replace("%", "%%", StringComparison.Ordinal);
            if (command) ret = ret.Replace("$", "$$", StringComparison.Ordinal);
            return "\"" + ret + "\"";
        }

        private static string UnitPath(string path)
        {
            // A condition takes the rest of the line as it is, without quotes, and only specifiers are special.
            return path.Replace("%", "%%", StringComparison.Ordinal);
        }

        private static string WindowsArgument(string text)
        {
            if (text.Length > 0 && !text.Any(c => c == ' ' || c == '"')) return text;
            // Backslashes are special only before a quote.
            StringBuilder sb = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in text)
            {
                if (c == '\\')
                {
                    slashes++;
                    continue;
                }
                sb.Append('\\', c == '"' ? slashes * 2 + 1 : slashes);
                slashes = 0;
                sb.Append(c);
            }
            return sb.Append('\\', slashes * 2).Append('"').ToString();
        }
    }
}

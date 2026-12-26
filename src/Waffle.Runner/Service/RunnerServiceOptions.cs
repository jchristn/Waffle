namespace Waffle.Runner.Service
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using Waffle.Runner.Protocol;

    /// <summary>
    /// What a service starts and where its files go. It never holds a key, because service files are not secret.
    /// </summary>
    public class RunnerServiceOptions
    {
        private Dictionary<string, string> _Environment = new Dictionary<string, string>(StringComparer.Ordinal);
        private string _Executable = "";
        private List<string> _Arguments = new List<string>();
        private string _RunnerFolder = "";
        private string _HomeFolder = "";
        private string _User = "";

        /// <summary>
        /// Full path of the program.
        /// 1 to 4096 characters without control characters.
        /// </summary>
        public string Executable
        {
            get { return _Executable; }
            set { _Executable = Clean(value); }
        }

        /// <summary>
        /// Arguments. Each is passed as one argument, whatever it contains.
        /// At most 64 without control characters.
        /// </summary>
        public List<string> Arguments
        {
            get { return _Arguments; }
            set { _Arguments = CleanAll(value); }
        }

        /// <summary>
        /// Folder of the runner, where the service writes its log.
        /// 1 to 4096 characters without control characters.
        /// </summary>
        public string RunnerFolder
        {
            get { return _RunnerFolder; }
            set { _RunnerFolder = Clean(value); }
        }

        /// <summary>
        /// Home folder of the user.
        /// 1 to 4096 characters without control characters.
        /// </summary>
        public string HomeFolder
        {
            get { return _HomeFolder; }
            set { _HomeFolder = Clean(value); }
        }

        /// <summary>
        /// Account for the scheduled task, for example OFFICE\\sam. Used on Windows only.
        /// 1 to 4096 characters without control characters.
        /// </summary>
        public string User
        {
            get { return _User; }
            set { _User = Clean(value); }
        }

        /// <summary>
        /// Environment variables for launchd and systemd. Not null. At most 64. Do not put keys here: use keys.env.
        /// </summary>
        public Dictionary<string, string> Environment
        {
            get { return _Environment; }
            set
            {
                ArgumentNullException.ThrowIfNull(value);
                if (value.Count > 64) throw new ArgumentException("At most 64 variables are possible.", nameof(value));
                foreach (KeyValuePair<string, string> p in value)
                {
                    RunnerGuard.Variable(p.Key, nameof(Environment));
                    if (p.Value == null || p.Value.Any(Char.IsControl)) throw new ArgumentException("The value of " + p.Key + " is null or has control characters.", nameof(value));
                }
                _Environment = value;
            }
        }

        /// <summary>
        /// Throw when a required value is missing.
        /// </summary>
        /// <param name="kind">Kind of service.</param>
        /// <exception cref="ArgumentException">A value is missing or a path is not absolute.</exception>
        public void Validate(RunnerServiceKindEnum kind)
        {
            RunnerGuard.Defined(kind, nameof(kind));
            // Both collections can change after they were set, and a line break in one would add settings to the service.
            Arguments = _Arguments;
            Environment = _Environment;
            if (Executable.Length < 1) throw new ArgumentException("Executable is required.");
            if (RunnerFolder.Length < 1) throw new ArgumentException("RunnerFolder is required.");
            if (HomeFolder.Length < 1) throw new ArgumentException("HomeFolder is required.");
            if (kind == RunnerServiceKindEnum.TaskScheduler && User.Length < 1) throw new ArgumentException("User is required.");
            // A file for Windows is also made on other systems by tests, so only the rule of the current system is applied.
            if (kind != RunnerServiceKindEnum.TaskScheduler && !Executable.StartsWith('/')) throw new ArgumentException("Executable must be an absolute path.");
        }

        private static string Clean(string value)
        {
            return RunnerGuard.Name(value, 4096, nameof(value));
        }

        private static List<string> CleanAll(List<string> value)
        {
            RunnerGuard.Items(value, 64, nameof(value));
            foreach (string v in value) if (v.Length > 4096 || v.Any(Char.IsControl)) throw new ArgumentException("An argument is too long or has control characters.", nameof(value));
            return value;
        }
    }
}

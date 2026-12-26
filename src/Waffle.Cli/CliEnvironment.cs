namespace Waffle.Cli
{
    using System;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Subjects;

    /// <summary>
    /// The process environment the CLI runs in: streams, redirection state, environment variables and test hooks.
    /// Tests build one with string writers to run the CLI in-process.
    /// </summary>
    public class CliEnvironment
    {
        private TextWriter _Stdout = TextWriter.Null;
        private TextWriter _Stderr = TextWriter.Null;
        private TextReader _Stdin = TextReader.Null;
        private Func<string, string?> _GetEnvironmentVariable = Environment.GetEnvironmentVariable;
        private string _CurrentDirectory = Directory.GetCurrentDirectory();
        private int? _TerminalWidth = null;

        /// <summary>
        /// Standard output: only the JSON report (or the requested output) goes here.
        /// Not null.
        /// </summary>
        public TextWriter Stdout
        {
            get { return _Stdout; }
            set { _Stdout = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Standard error: progress, summaries, warnings and errors.
        /// Not null.
        /// </summary>
        public TextWriter Stderr
        {
            get { return _Stderr; }
            set { _Stderr = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Standard input, for the harness confirmation prompt.
        /// Not null.
        /// </summary>
        public TextReader Stdin
        {
            get { return _Stdin; }
            set { _Stdin = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True when stdout is redirected.
        /// </summary>
        public bool StdoutRedirected { get; set; } = true;

        /// <summary>
        /// True when stderr is redirected (no colors, plain progress lines).
        /// </summary>
        public bool StderrRedirected { get; set; } = true;

        /// <summary>
        /// True when stdin is redirected (not interactive).
        /// </summary>
        public bool StdinRedirected { get; set; } = true;

        /// <summary>
        /// Environment variable lookup.
        /// Not null.
        /// </summary>
        public Func<string, string?> GetEnvironmentVariable
        {
            get { return _GetEnvironmentVariable; }
            set { _GetEnvironmentVariable = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// Current directory for relative paths.
        /// Not null.
        /// </summary>
        public string CurrentDirectory
        {
            get { return _CurrentDirectory; }
            set { _CurrentDirectory = CliGuard.NotNull(value); }
        }

        /// <summary>
        /// True to disable colors regardless of redirection (also set by NO_COLOR).
        /// </summary>
        public bool NoColor { get; set; } = false;

        /// <summary>
        /// Width of the terminal in cells, or null when unknown (redirected output).
        /// Clamped to 1 to 10000. Default null.
        /// </summary>
        public int? TerminalWidth
        {
            get { return _TerminalWidth; }
            set { _TerminalWidth = value == null ? null : Math.Clamp(value.Value, 1, 10000); }
        }

        /// <summary>
        /// Folder for profiles.json and settings.json; null uses WAFFLE_CONFIG_DIR or the user's config folder.
        /// </summary>
        public string? ConfigDirectory { get; set; } = null;

        /// <summary>
        /// Test hook: builds subjects instead of SubjectFactory.Create. Null uses the factory.
        /// </summary>
        public Func<SubjectSpec, SubjectBuildResult>? SubjectFactoryOverride { get; set; } = null;

        /// <summary>
        /// Opens the TUI. Null uses WaffleTuiApp.RunAsync.
        /// </summary>
        public Func<CliEnvironment, TuiLaunchOptions, CancellationToken, Task<int>>? TuiLauncher { get; set; } = null;

        /// <summary>
        /// True when the session is interactive (stdin and stdout are terminals).
        /// </summary>
        public bool Interactive
        {
            get { return !StdinRedirected && !StdoutRedirected; }
        }

        /// <summary>
        /// The environment of the current process.
        /// </summary>
        /// <returns>Environment.</returns>
        public static CliEnvironment FromProcess()
        {
            CliEnvironment env = new CliEnvironment();
            env.Stdout = global::System.Console.Out;
            env.Stderr = new Waffle.Cli.Console.MessageWriter(global::System.Console.Error);
            env.Stdin = global::System.Console.In;
            env.StdoutRedirected = global::System.Console.IsOutputRedirected;
            env.StderrRedirected = global::System.Console.IsErrorRedirected;
            env.StdinRedirected = global::System.Console.IsInputRedirected;
            env.NoColor = !String.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR"));
            try
            {
                if (!env.StderrRedirected || !env.StdoutRedirected)
                {
                    int width = global::System.Console.WindowWidth;
                    if (width > 0) env.TerminalWidth = width;
                }
            }
            catch (IOException)
            {
                env.TerminalWidth = null;
            }
            return env;
        }

        /// <summary>
        /// Resolve a path against the current directory.
        /// </summary>
        /// <param name="path">Path.</param>
        /// <returns>Full path.</returns>
        public string ResolvePath(string? path)
        {
            if (String.IsNullOrEmpty(path)) return CurrentDirectory;
            if (path.StartsWith("~/", StringComparison.Ordinal) || path == "~")
            {
                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                path = Path.Combine(home, path.Length > 2 ? path.Substring(2) : "");
            }
            return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(CurrentDirectory, path));
        }

        /// <summary>
        /// The config folder in effect.
        /// </summary>
        /// <returns>Folder path.</returns>
        public string ResolveConfigDirectory()
        {
            if (!String.IsNullOrEmpty(ConfigDirectory)) return ConfigDirectory;
            string? fromEnv = GetEnvironmentVariable("WAFFLE_CONFIG_DIR");
            if (!String.IsNullOrEmpty(fromEnv)) return fromEnv;
            return Profiles.ConfigPaths.DefaultDirectory();
        }
    }
}

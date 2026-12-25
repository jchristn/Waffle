namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli;
    using Waffle.Subjects;

    /// <summary>
    /// Runs the CLI in-process with captured streams, a private config folder and a controlled environment.
    /// </summary>
    public static class CliHarness
    {
        private static readonly ConcurrentBag<string> _Folders = new ConcurrentBag<string>();
        private static int _Registered = 0;

        /// <summary>
        /// Create a fresh temporary folder, removed when the test process ends.
        /// </summary>
        /// <returns>Path.</returns>
        public static string TempDir()
        {
            string dir = Path.Combine(Path.GetTempPath(), "waffle-cli-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            if (Interlocked.Exchange(ref _Registered, 1) == 0) AppDomain.CurrentDomain.ProcessExit += (sender, e) => RemoveFolders();
            _Folders.Add(dir);
            return dir;
        }

        private static void RemoveFolders()
        {
            foreach (string dir in _Folders)
            {
                try
                {
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Something still holds a file; the system clears its temporary folder later.
                }
            }
        }

        /// <summary>
        /// Build a redirected, colorless environment with captured streams.
        /// </summary>
        /// <param name="stdout">Captured stdout.</param>
        /// <param name="stderr">Captured stderr.</param>
        /// <param name="variables">Environment variables visible to the CLI, or null for none.</param>
        /// <returns>Environment.</returns>
        public static CliEnvironment Env(StringWriter stdout, StringWriter stderr, Dictionary<string, string>? variables)
        {
            Dictionary<string, string> vars = variables ?? new Dictionary<string, string>();
            string dir = TempDir();
            CliEnvironment env = new CliEnvironment
            {
                Stdout = stdout,
                Stderr = stderr,
                Stdin = new StringReader(""),
                StdoutRedirected = true,
                StderrRedirected = true,
                StdinRedirected = true,
                CurrentDirectory = dir,
                ConfigDirectory = Path.Combine(dir, "config"),
                GetEnvironmentVariable = name =>
                {
                    string? v;
                    return vars.TryGetValue(name, out v) ? v : null;
                }
            };
            return env;
        }

        /// <summary>
        /// Run the CLI.
        /// </summary>
        /// <param name="args">Arguments.</param>
        /// <param name="configure">Changes to the environment before the run, or null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Result.</returns>
        public static async Task<CliRunResult> RunAsync(string[] args, Action<CliEnvironment>? configure, CancellationToken token)
        {
            StringWriter stdout = new StringWriter();
            StringWriter stderr = new StringWriter();
            CliEnvironment env = Env(stdout, stderr, null);
            if (configure != null) configure(env);
            int code = await WaffleCli.RunAsync(args, env, token).ConfigureAwait(false);
            return new CliRunResult { ExitCode = code, Stdout = stdout.ToString(), Stderr = stderr.ToString() };
        }

        /// <summary>
        /// A factory override that returns an EchoSubject for every spec.
        /// </summary>
        /// <param name="subject">Subject to return, or null for a new EchoSubject per spec.</param>
        /// <param name="seen">Receives each spec, or null.</param>
        /// <returns>Override.</returns>
        public static Func<SubjectSpec, SubjectBuildResult> Echo(EchoSubject? subject, List<SubjectSpec>? seen)
        {
            return spec =>
            {
                if (seen != null) seen.Add(spec);
                return new SubjectBuildResult { Subject = subject ?? new EchoSubject(spec.Model) };
            };
        }

        /// <summary>
        /// Throw when a condition is false.
        /// </summary>
        /// <param name="condition">Condition.</param>
        /// <param name="message">Failure message.</param>
        /// <exception cref="InvalidOperationException">Condition is false.</exception>
        public static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        /// <summary>
        /// Assert an exit code, including both streams in the failure message.
        /// </summary>
        /// <param name="result">Result.</param>
        /// <param name="expected">Expected exit code.</param>
        /// <exception cref="InvalidOperationException">Mismatch.</exception>
        public static void ExpectExit(CliRunResult result, int expected)
        {
            if (result.ExitCode != expected)
                throw new InvalidOperationException("Expected exit " + expected + ", got " + result.ExitCode + ". stderr: " + Clip(result.Stderr) + " stdout: " + Clip(result.Stdout));
        }

        private static string Clip(string s)
        {
            return s.Length > 600 ? s.Substring(0, 600) + "..." : s;
        }
    }
}

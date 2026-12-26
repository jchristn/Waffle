namespace Waffle.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Runtime.InteropServices;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Runs one server for the life of a process: arguments, settings, signals and the exit code.
    /// </summary>
    public static class ServerRunner
    {
        /// <summary>
        /// Exit code that asks a supervisor to start the process again.
        /// </summary>
        public const int RestartExitCode = 75;

        private const string _DefaultPath = "waffle.json";
        private const string _Usage = "Usage: Waffle.Server [--settings <file>]";
        private static readonly string _Help = String.Join(Environment.NewLine, new string[]
        {
            "The Waffle server: the REST interface, MCP and the runs behind the dashboard.",
            "",
            _Usage,
            "",
            "Options:",
            "  --settings <file>  Settings file. It must exist. Default: WAFFLE_SETTINGS, then " + _DefaultPath + " in the current",
            "                     folder, which may be missing.",
            "  --help             Show this text.",
            "  --version          Show the version.",
            "",
            "Each setting can also come from an environment variable, such as WAFFLE_REST_PORT for rest.port. It wins over the file.",
            "Exit codes: 0 stopped, 1 not started, " + RestartExitCode + " asks the supervisor to start the server again.",
            "docs/SERVER.md lists every setting."
        });

        /// <summary>
        /// Run until a signal, a cancellation or a restart request.
        /// </summary>
        /// <param name="args">Arguments.</param>
        /// <param name="environment">Reads an environment variable.</param>
        /// <param name="names">Names of the environment variables that are set, to warn about misspelled ones.</param>
        /// <param name="output">Normal output.</param>
        /// <param name="error">Error output.</param>
        /// <param name="token">Stops the server.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> RunAsync(string[] args, Func<string, string?> environment, IEnumerable<string> names, TextWriter output, TextWriter error, CancellationToken token = default)
        {
            Require.NotNull(args, nameof(args));
            Require.NotNull(environment, nameof(environment));
            Require.NotNull(names, nameof(names));
            Require.NotNull(output, nameof(output));
            Require.NotNull(error, nameof(error));
            if (args.Contains("--help") || args.Contains("-h"))
            {
                await output.WriteLineAsync(_Help).ConfigureAwait(false);
                return 0;
            }
            if (args.Contains("--version"))
            {
                await output.WriteLineAsync("Waffle server " + WaffleServer.ReadVersion()).ConfigureAwait(false);
                return 0;
            }
            string? variable = environment("WAFFLE_SETTINGS");
            string? given = String.IsNullOrEmpty(variable) ? null : variable;
            string source = "WAFFLE_SETTINGS";
            if (args.Length > 0)
            {
                string? mistake = args[0] != "--settings" ? "There is no option " + args[0] + "." : args.Length < 2 || String.IsNullOrWhiteSpace(args[1]) ? "--settings needs the path of a file." : args.Length > 2 ? "Only one settings file can be given, so " + args[2] + " is too much." : null;
                if (mistake != null)
                {
                    await error.WriteLineAsync(mistake + Environment.NewLine + _Usage).ConfigureAwait(false);
                    return 1;
                }
                given = args[1];
                source = "--settings";
            }
            List<string> warnings = EnvironmentNames.Warnings(names);
            string? missing = given == null || File.Exists(given) ? null : Missing(given, source);
            if (missing != null)
            {
                await FailAsync(error, warnings, missing).ConfigureAwait(false);
                return 1;
            }

            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token);
            void OnSignal(PosixSignalContext context)
            {
                context.Cancel = true;
                stop.Cancel();
            }
            using PosixSignalRegistration interrupt = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnSignal);
            using PosixSignalRegistration terminate = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnSignal);
            try
            {
                SettingsManager settings = SettingsManager.Load(given ?? _DefaultPath, environment);
                await StartChecks.CheckAsync(settings.Current, null, 0, stop.Token).ConfigureAwait(false);
                WaffleServer server = new WaffleServer(settings);
                await using (server.ConfigureAwait(false))
                {
                    foreach (string warning in warnings)
                    {
                        server.Services.Logging.Warn("[Settings] " + warning);
                        if (!settings.Current.Logging.Console) await error.WriteLineAsync("Warning: " + warning).ConfigureAwait(false);
                    }
                    // From here on the log has them.
                    warnings.Clear();
                    await server.StartAsync(stop.Token).ConfigureAwait(false);
                    await output.WriteLineAsync("Waffle server " + server.Version + " is listening on " + server.BaseUrl).ConfigureAwait(false);
                    bool restart = await server.WaitForStopAsync(stop.Token).ConfigureAwait(false);
                    await server.StopAsync().ConfigureAwait(false);
                    return restart ? RestartExitCode : 0;
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                return 0;
            }
            catch (Exception e) when (e is ServerException || e is IOException || e is InvalidOperationException || e is ArgumentException || e is UnauthorizedAccessException || e is System.Net.Sockets.SocketException)
            {
                await FailAsync(error, warnings, e.Message).ConfigureAwait(false);
                return 1;
            }
        }

        private static string Missing(string path, string source)
        {
            string full = Path.GetFullPath(path);
            string found = Directory.Exists(full) ? "is a folder" : "does not exist";
            return "The settings file " + full + ", which " + source + " names, " + found + ". Correct the path, or create the file. A file with {} uses every default.";
        }

        private static async Task FailAsync(TextWriter error, List<string> warnings, string message)
        {
            // A misspelled variable is often the reason.
            foreach (string warning in warnings) await error.WriteLineAsync("Warning: " + warning).ConfigureAwait(false);
            await error.WriteLineAsync("The server did not start: " + message).ConfigureAwait(false);
        }
    }
}

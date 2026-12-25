namespace Waffle.Server
{
    using System;
    using System.IO;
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

        /// <summary>
        /// Run until a signal, a cancellation or a restart request.
        /// </summary>
        /// <param name="args">Arguments.</param>
        /// <param name="environment">Reads an environment variable.</param>
        /// <param name="output">Normal output.</param>
        /// <param name="error">Error output.</param>
        /// <param name="token">Stops the server.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> RunAsync(string[] args, Func<string, string?> environment, TextWriter output, TextWriter error, CancellationToken token = default)
        {
            Require.NotNull(args, nameof(args));
            Require.NotNull(environment, nameof(environment));
            Require.NotNull(output, nameof(output));
            Require.NotNull(error, nameof(error));
            string path = environment("WAFFLE_SETTINGS") ?? "waffle.json";
            if (args.Length == 2 && args[0] == "--settings") path = args[1];
            else if (args.Length > 0)
            {
                await error.WriteLineAsync("Usage: Waffle.Server [--settings <file>]").ConfigureAwait(false);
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
                WaffleServer server = new WaffleServer(SettingsManager.Load(path, environment));
                await using (server.ConfigureAwait(false))
                {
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
                await error.WriteLineAsync("The server did not start: " + e.Message).ConfigureAwait(false);
                return 1;
            }
        }
    }
}

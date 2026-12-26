namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;

    /// <summary>
    /// Writes command output to stdout or a file (UTF-8 without BOM). Thread safe (stateless).
    /// </summary>
    public static class OutputFiles
    {
        /// <summary>
        /// Write text to a file, creating its folder; "-" or null writes to stdout.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="path">Path, "-" or null.</param>
        /// <param name="text">Text.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The full path written, or "stdout".</returns>
        public static async Task<string> WriteAsync(CliEnvironment env, string? path, string text, CancellationToken token)
        {
            CliGuard.NotNull(text, nameof(text));
            ArgumentNullException.ThrowIfNull(env);
            if (String.IsNullOrEmpty(path) || path == "-")
            {
                await env.Stdout.WriteAsync(text.AsMemory(), token).ConfigureAwait(false);
                if (!text.EndsWith("\n", StringComparison.Ordinal)) await env.Stdout.WriteLineAsync().ConfigureAwait(false);
                await env.Stdout.FlushAsync(token).ConfigureAwait(false);
                return "stdout";
            }
            string full = env.ResolvePath(path);
            string? dir = Path.GetDirectoryName(full);
            if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            await File.WriteAllTextAsync(full, text, new UTF8Encoding(false), token).ConfigureAwait(false);
            return full;
        }

        /// <summary>
        /// Write a result that must not be lost to an exception. A failure is printed as an error that names the option. Cannot be
        /// canceled, because Ctrl+C still writes what there is.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="option">Option that named the file. Not blank.</param>
        /// <param name="path">Path, or "-" or null for stdout.</param>
        /// <param name="text">Text. Not null.</param>
        /// <param name="written">Receives the full path of a file that was written. Not null.</param>
        /// <returns>True when it was written.</returns>
        /// <exception cref="ArgumentNullException">An argument other than path is null.</exception>
        /// <exception cref="ArgumentException">option is blank.</exception>
        public static async Task<bool> TryWriteAsync(CliEnvironment env, string option, string? path, string text, List<string> written)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentException.ThrowIfNullOrWhiteSpace(option);
            ArgumentNullException.ThrowIfNull(text);
            ArgumentNullException.ThrowIfNull(written);
            try
            {
                string where = await WriteAsync(env, path, text, CancellationToken.None).ConfigureAwait(false);
                if (where != "stdout") written.Add(where);
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                await env.Stderr.WriteLineAsync("Error: " + (String.IsNullOrEmpty(path) || path == "-" ? "stdout" : option + " " + env.ResolvePath(path)) + " could not be written: " + ex.Message).ConfigureAwait(false);
                return false;
            }
        }
    }
}

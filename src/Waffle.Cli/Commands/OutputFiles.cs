namespace Waffle.Cli.Commands
{
    using System;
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
    }
}

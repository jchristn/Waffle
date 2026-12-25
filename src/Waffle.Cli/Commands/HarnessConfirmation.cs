namespace Waffle.Cli.Commands
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;

    /// <summary>
    /// Asks before a command starts a real agent harness. Shared by run and check.
    /// </summary>
    public static class HarnessConfirmation
    {
        /// <summary>
        /// Confirm a harness run: true when --yes was given or the user answered yes; throws when not interactive and
        /// --yes is missing.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="a">Parsed arguments (reads --yes).</param>
        /// <param name="harness">Harness name.</param>
        /// <param name="sandboxRoot">Folder the sandboxes are created under.</param>
        /// <param name="what">What will happen, for example "run a real agent with real tools".</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>True to continue.</returns>
        /// <exception cref="CliUsageException">Not interactive and --yes is missing.</exception>
        public static async Task<bool> ConfirmAsync(CliEnvironment env, ParsedArguments a, string? harness, string sandboxRoot, string what, CancellationToken token)
        {
            CliGuard.NotNull(sandboxRoot, nameof(sandboxRoot));
            CliGuard.NotNull(what, nameof(what));
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(a);
            if (a.GetFlag("--yes")) return true;
            if (env.StdinRedirected)
                throw new CliUsageException("Harness '" + harness + "' will " + what + " in sandboxes under " + sandboxRoot + ". Pass --yes to confirm when not interactive.");
            await env.Stderr.WriteAsync("Harness '" + harness + "' will " + what + " in temporary sandboxes under " + sandboxRoot + ". Continue? [y/N] ").ConfigureAwait(false);
            await env.Stderr.FlushAsync(token).ConfigureAwait(false);
            string answer = ((await env.Stdin.ReadLineAsync(token).ConfigureAwait(false)) ?? "").Trim();
            if (String.Equals(answer, "y", StringComparison.OrdinalIgnoreCase) || String.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase)) return true;
            await env.Stderr.WriteLineAsync("Canceled.").ConfigureAwait(false);
            return false;
        }
    }
}

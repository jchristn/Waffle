namespace Waffle.Cli.Commands
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Profiles;
    using Waffle.Cli.Tui;

    /// <summary>
    /// waffle tui: open the terminal UI.
    /// </summary>
    public class TuiCommand : ICliCommand
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "tui"; }
        }

        /// <inheritdoc />
        public string Summary
        {
            get { return "Open the terminal UI."; }
        }

        /// <inheritdoc />
        public string UsageLine
        {
            get { return "tui [--results-dir <dir>]"; }
        }

        /// <inheritdoc />
        public int MaxPositionals
        {
            get { return 0; }
        }

        /// <inheritdoc />
        public List<OptionDefinition> Options()
        {
            return OptionTables.Tui();
        }

        /// <inheritdoc />
        public Task<int> ExecuteAsync(CliEnvironment env, ParsedArguments a, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(a, nameof(a));
            if (!env.Interactive) throw new CliUsageException("The TUI needs an interactive terminal; use the CLI commands instead.");
            return LaunchAsync(env, BuildOptions(env, a), token);
        }

        /// <summary>
        /// Build launch options from settings and arguments.
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="a">Parsed arguments, or null.</param>
        /// <returns>Options.</returns>
        public static TuiLaunchOptions BuildOptions(CliEnvironment env, ParsedArguments? a)
        {
            CliGuard.NotNull(env, nameof(env));
            string configDir = env.ResolveConfigDirectory();
            CliSettings settings = new CliSettingsStore(configDir).Load();
            string? results = a != null ? a.GetString("--results-dir") : null;
            return new TuiLaunchOptions
            {
                Env = env,
                Settings = settings,
                ConfigDirectory = configDir,
                ResultsDirectory = env.ResolvePath(results ?? settings.ResultsDirectory)
            };
        }

        /// <summary>
        /// Launch the TUI through the environment's launcher (or WaffleTuiApp).
        /// </summary>
        /// <param name="env">Environment.</param>
        /// <param name="options">Options.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Exit code.</returns>
        public static async Task<int> LaunchAsync(CliEnvironment env, TuiLaunchOptions options, CancellationToken token)
        {
            CliGuard.NotNull(env, nameof(env));
            CliGuard.NotNull(options, nameof(options));
            int code;
            if (env.TuiLauncher != null) code = await env.TuiLauncher(env, options, token).ConfigureAwait(false);
            else code = await WaffleTuiApp.RunAsync(options, token).ConfigureAwait(false);
            if (code == WaffleTuiApp.FallbackExitCode)
            {
                await env.Stderr.WriteLineAsync("The terminal is too small or not interactive for the TUI. Use the CLI commands instead (waffle --help).").ConfigureAwait(false);
                return ExitCodes.Usage;
            }
            return code;
        }
    }
}

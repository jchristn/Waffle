namespace Waffle.Cli.Tui
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Hosting;
    using TUIKit.Modals;
    using TUIKit.Terminal;
    using Waffle.Cli.Profiles;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Reporting;

    /// <summary>
    /// Entry point of the Waffle terminal UI (waffle, waffle tui, waffle view). The TUI uses the same library calls as
    /// the CLI and adds no behavior of its own. When the terminal is not interactive or too small, RunAsync returns
    /// FallbackExitCode without touching the terminal so the caller can take the CLI path.
    /// </summary>
    public static class WaffleTuiApp
    {
        private static int _MinimumWidth = 80;
        private static int _MinimumHeight = 24;

        /// <summary>
        /// Exit code RunAsync returns when the TUI cannot run here and the caller should fall back to the CLI.
        /// </summary>
        public static int FallbackExitCode
        {
            get { return -1; }
        }

        /// <summary>
        /// Smallest terminal width the TUI runs in. Default 80.
        /// Minimum 1, maximum 10000.
        /// </summary>
        public static int MinimumWidth
        {
            get { return _MinimumWidth; }
            set { _MinimumWidth = CliGuard.Range(value, 1, 10000); }
        }

        /// <summary>
        /// Smallest terminal height the TUI runs in. Default 24.
        /// Minimum 1, maximum 10000.
        /// </summary>
        public static int MinimumHeight
        {
            get { return _MinimumHeight; }
            set { _MinimumHeight = CliGuard.Range(value, 1, 10000); }
        }

        /// <summary>
        /// True when the TUI can run: stdin and stdout are terminals and the window is at least the minimum size.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <returns>True when the TUI can run.</returns>
        /// <exception cref="ArgumentNullException">Env is null.</exception>
        public static bool CanRun(CliEnvironment env)
        {
            ArgumentNullException.ThrowIfNull(env);
            if (env.StdinRedirected || env.StdoutRedirected) return false;
            int width;
            int height;
            try
            {
                width = Console.WindowWidth;
                height = Console.WindowHeight;
            }
            catch (System.IO.IOException)
            {
                return false;
            }
            catch (PlatformNotSupportedException)
            {
                return false;
            }
            return CanRun(env, width, height);
        }

        /// <summary>
        /// True when the TUI can run in a terminal of the given size.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="width">Terminal width.</param>
        /// <param name="height">Terminal height.</param>
        /// <returns>True when the TUI can run.</returns>
        /// <exception cref="ArgumentNullException">Env is null.</exception>
        public static bool CanRun(CliEnvironment env, int width, int height)
        {
            ArgumentNullException.ThrowIfNull(env);
            if (env.StdinRedirected || env.StdoutRedirected) return false;
            return width >= MinimumWidth && height >= MinimumHeight;
        }

        /// <summary>
        /// Run the TUI on the real terminal until the user quits.
        /// </summary>
        /// <param name="options">Launch options. Not null.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>0 when the user quit, or FallbackExitCode when the TUI cannot run here.</returns>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        public static async Task<int> RunAsync(TuiLaunchOptions options, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (!CanRun(options.Env)) return FallbackExitCode;

            string configDir = !String.IsNullOrEmpty(options.ConfigDirectory) ? options.ConfigDirectory : options.Env.ResolveConfigDirectory();
            TuiContext context = new TuiContext(options, new ProfileStore(configDir), new CliSettingsStore(configDir), null);
            using (ConsoleBackend backend = new ConsoleBackend())
            using (TuiApplication app = new TuiApplication(backend))
            {
                int width = 120;
                try
                {
                    width = Console.WindowWidth;
                }
                catch (System.IO.IOException)
                {
                    width = 120;
                }
                WaffleTuiShell shell = new WaffleTuiShell(app, context, width >= 100);
                Shell.ShellSetup.Configure(shell);
                _ = shell.Reports.RefreshAsync();
                shell.Navigate(Shell.ShellSetup.RouteIds.Dashboard);
                if (!String.IsNullOrEmpty(options.ReportPath))
                {
                    EvaluationReport? report = await ReportLibrary.TryReadAsync(options.ReportPath, token).ConfigureAwait(false);
                    if (report != null)
                    {
                        shell.Navigate(Shell.ShellSetup.RouteIds.Reports);
                        shell.Show(new ReportScreen(shell, report, options.ReportPath));
                    }
                    else
                    {
                        shell.Notify("Could not read report " + options.ReportPath, NotificationSeverity.Error);
                    }
                }
                await app.RunAsync(token).ConfigureAwait(false);
                return 0;
            }
        }
    }
}

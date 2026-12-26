namespace Waffle.Cli.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Hosting;
    using TUIKit.Modals;
    using TUIKit.Terminal;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Profiles;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;
    using Waffle.Journaling;
    using Waffle.Reporting;

    /// <summary>
    /// Entry point of the Waffle terminal UI (waffle, waffle tui, waffle view). The TUI uses the same library calls as
    /// the CLI and adds no behavior of its own. When the terminal is not interactive or too small, RunAsync returns
    /// FallbackExitCode without touching the terminal so the caller can take the CLI path.
    /// </summary>
    public static class WaffleTuiApp
    {
        private static readonly TimeSpan _LastWait = TimeSpan.FromSeconds(30);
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
        /// <param name="token">Canceling it ends the TUI as Quit does, without a question.</param>
        /// <returns>0 when the user quit, or FallbackExitCode when the TUI cannot run here.</returns>
        /// <exception cref="ArgumentNullException">Options is null.</exception>
        public static async Task<int> RunAsync(TuiLaunchOptions options, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(options);
            if (!CanRun(options.Env)) return FallbackExitCode;

            string configDir = !String.IsNullOrEmpty(options.ConfigDirectory) ? options.ConfigDirectory : options.Env.ResolveConfigDirectory();
            TuiContext context = new TuiContext(options, new ProfileStore(configDir), new CliSettingsStore(configDir), null);
            Shell.QuitControl quit;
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
                quit = shell.Quit;
                await LoopAsync(shell, token).ConfigureAwait(false);
            }
            await DescribeAsync(options.Env, quit.Stopped).ConfigureAwait(false);
            return 0;
        }

        /// <summary>
        /// Run the shell until the user quits, and until the runs that quitting stopped have written their partial reports.
        /// </summary>
        /// <param name="shell">Shell. Not null.</param>
        /// <param name="token">Canceling it ends the TUI as Quit does, without a question.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">shell is null.</exception>
        public static async Task LoopAsync(WaffleTuiShell shell, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(shell);
            // A signal lets the runs write their partial reports first, like Quit.
            using (token.Register(shell.Quit.Request))
            {
                try
                {
                    await shell.App.RunAsync(CancellationToken.None).ConfigureAwait(false);
                }
                catch (System.IO.IOException) when (token.IsCancellationRequested)
                {
                    // The terminal is gone, which is what SIGHUP says.
                }
            }
            if (shell.Quit.AtOnce) return;
            // The UI may have ended with its terminal, before the runs did.
            shell.Quit.Abandon();
            await shell.Runs.WaitAsync(_LastWait).ConfigureAwait(false);
        }

        /// <summary>
        /// Print where the partial report of each run is that quitting stopped, and how to continue the run.
        /// </summary>
        /// <param name="env">Environment. Not null.</param>
        /// <param name="runs">Runs. Not null.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static async Task DescribeAsync(CliEnvironment env, IReadOnlyList<RunHandle> runs)
        {
            ArgumentNullException.ThrowIfNull(env);
            ArgumentNullException.ThrowIfNull(runs);
            try
            {
                foreach (RunHandle run in runs)
                {
                    string? journal = run.Journal;
                    bool resumable = journal != null && System.IO.File.Exists(journal);
                    // A run that never began has nothing to continue.
                    if (run.Written == null && !resumable) continue;
                    await env.Stderr.WriteLineAsync(CliText.Printable(run.Model) + ": " + (run.Written == null ? "stopped without a report." : "wrote " + run.Written)).ConfigureAwait(false);
                    if (!resumable) continue;
                    using (FileRunJournal file = new FileRunJournal(journal!)) await env.Stderr.WriteLineAsync("  Continue this run with: " + await JournalFiles.ResumeLineAsync(env, file).ConfigureAwait(false)).ConfigureAwait(false);
                }
            }
            catch (System.IO.IOException)
            {
                // Nobody can read it when the terminal is gone.
            }
        }
    }
}

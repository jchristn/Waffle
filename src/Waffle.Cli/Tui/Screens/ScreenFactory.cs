namespace Waffle.Cli.Tui.Screens
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Modals;
    using Waffle.Reporting;

    /// <summary>
    /// Creates the root screen of each route, and runs the shell-level actions that need screens.
    /// </summary>
    public static class ScreenFactory
    {
        /// <summary>
        /// Dashboard.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Dashboard(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new DashboardScreen(shell);
        }

        /// <summary>
        /// New evaluation wizard.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen NewEvaluation(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new NewEvaluationWizardScreen(shell, null);
        }

        /// <summary>
        /// Runs.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Runs(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new RunsScreen(shell);
        }

        /// <summary>
        /// Models.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Models(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new ModelsScreen(shell);
        }

        /// <summary>
        /// Reports.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Reports(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new ReportsScreen(shell);
        }

        /// <summary>
        /// Leaderboard.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Leaderboard(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new LeaderboardScreen(shell);
        }

        /// <summary>
        /// Compare.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Compare(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new ComparePickerScreen(shell);
        }

        /// <summary>
        /// Trends.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Trends(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new TrendsScreen(shell, null);
        }

        /// <summary>
        /// Dimensions.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Dimensions(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new DimensionsScreen(shell);
        }

        /// <summary>
        /// Templates.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Templates(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new TemplatesScreen(shell);
        }

        /// <summary>
        /// Settings.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen Settings(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new SettingsScreen(shell);
        }

        /// <summary>
        /// About.
        /// </summary>
        /// <param name="shell">Shell.</param>
        /// <returns>Screen.</returns>
        public static ITuiScreen About(WaffleTuiShell shell)
        {
            CliGuard.NotNull(shell, nameof(shell));
            return new AboutScreen(shell);
        }

        /// <summary>
        /// Ask for a report path and open it in the Reports route.
        /// </summary>
        /// <param name="shell">Shell.</param>
        public static void OpenReportFile(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            _ = Task.Run(async () =>
            {
                string? path = await shell.PromptAsync("Report file (.json)", "").ConfigureAwait(false);
                if (String.IsNullOrWhiteSpace(path)) return;
                string full = shell.Context.Options.Env.ResolvePath(path.Trim());
                EvaluationReport? report = await ReportLibrary.TryReadAsync(full, CancellationToken.None).ConfigureAwait(false);
                shell.Post(() =>
                {
                    if (report == null)
                    {
                        shell.Notify("Could not read a Waffle report from " + full, NotificationSeverity.Error);
                        return;
                    }
                    shell.Navigate(Shell.ShellSetup.RouteIds.Reports);
                    shell.Show(new ReportScreen(shell, report, full));
                });
            });
        }

        /// <summary>
        /// Quit, asking first when runs are active (they are canceled, and the TUI waits for their partial reports) or a template
        /// has unsaved changes.
        /// </summary>
        /// <param name="shell">Shell.</param>
        public static void Quit(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            shell.Quit.Ask();
        }
    }
}

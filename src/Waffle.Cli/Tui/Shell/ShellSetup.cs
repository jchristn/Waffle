namespace Waffle.Cli.Tui.Shell
{
    using System;
    using System.Globalization;
    using TUIKit.Modals;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;

    /// <summary>
    /// Registers the TUI's routes and commands on a shell.
    /// </summary>
    public static class ShellSetup
    {
        /// <summary>
        /// Route ids.
        /// </summary>
        public static class RouteIds
        {
            /// <summary>Dashboard.</summary>
            public const string Dashboard = "dashboard";

            /// <summary>New evaluation.</summary>
            public const string NewEvaluation = "new";

            /// <summary>Runs.</summary>
            public const string Runs = "runs";

            /// <summary>Models.</summary>
            public const string Models = "models";

            /// <summary>Reports.</summary>
            public const string Reports = "reports";

            /// <summary>Leaderboard.</summary>
            public const string Leaderboard = "leaderboard";

            /// <summary>Compare.</summary>
            public const string Compare = "compare";

            /// <summary>Trends.</summary>
            public const string Trends = "trends";

            /// <summary>Dimensions.</summary>
            public const string Dimensions = "dimensions";

            /// <summary>Templates.</summary>
            public const string Templates = "templates";

            /// <summary>Settings.</summary>
            public const string Settings = "settings";

            /// <summary>About.</summary>
            public const string About = "about";
        }

        /// <summary>
        /// Add every route and command.
        /// </summary>
        /// <param name="shell">Shell.</param>
        public static void Configure(WaffleTuiShell shell)
        {
            ArgumentNullException.ThrowIfNull(shell);
            AddRoutes(shell);
            AddCommands(shell);
        }

        private static void AddRoutes(WaffleTuiShell shell)
        {
            shell.AddRoute(new ShellRoute(RouteIds.Dashboard, "Dashboard", "", "g d", () => ScreenFactory.Dashboard(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.NewEvaluation, "New evaluation", "Evaluate", "g n", () => ScreenFactory.NewEvaluation(shell)));
            ShellRoute runs = new ShellRoute(RouteIds.Runs, "Runs", "Evaluate", "g u", () => ScreenFactory.Runs(shell));
            runs.Badge = () =>
            {
                int active = shell.Runs.RunningCount + shell.Runs.QueuedCount;
                return active > 0 ? active.ToString(CultureInfo.InvariantCulture) : null;
            };
            shell.AddRoute(runs);
            shell.AddRoute(new ShellRoute(RouteIds.Models, "Models", "Evaluate", "g m", () => ScreenFactory.Models(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.Reports, "Reports", "Results", "g r", () => ScreenFactory.Reports(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.Leaderboard, "Leaderboard", "Results", "g l", () => ScreenFactory.Leaderboard(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.Compare, "Compare", "Results", "g c", () => ScreenFactory.Compare(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.Trends, "Trends", "Results", "g t", () => ScreenFactory.Trends(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.Dimensions, "Dimensions", "Catalog", "g i", () => ScreenFactory.Dimensions(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.Templates, "Templates", "Catalog", "g p", () => ScreenFactory.Templates(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.Settings, "Settings", "System", "g s", () => ScreenFactory.Settings(shell)));
            shell.AddRoute(new ShellRoute(RouteIds.About, "About", "System", null, () => ScreenFactory.About(shell)));
        }

        private static void AddCommands(WaffleTuiShell shell)
        {
            shell.AddCommand(new ShellCommand("file.new", "New evaluation", "File", "ctrl+n", () => shell.Navigate(RouteIds.NewEvaluation)));
            shell.AddCommand(new ShellCommand("file.open", "Open report file...", "File", "ctrl+o", () => ScreenFactory.OpenReportFile(shell)));
            shell.AddCommand(new ShellCommand("file.refresh", "Reload reports", "File", "f5", () => shell.Reports.RefreshAsync()));
            shell.AddCommand(new ShellCommand("file.quit", "Quit", "File", "ctrl+q", () => ScreenFactory.Quit(shell)));

            AddNavigation(shell, new ShellCommand("eval.new", "New evaluation", "Evaluate", null, () => shell.Navigate(RouteIds.NewEvaluation)));
            AddNavigation(shell, new ShellCommand("eval.runs", "Runs", "Evaluate", null, () => shell.Navigate(RouteIds.Runs)));
            AddNavigation(shell, new ShellCommand("eval.models", "Models", "Evaluate", null, () => shell.Navigate(RouteIds.Models)));
            ShellCommand cancelAll = new ShellCommand("eval.cancel-all", "Cancel all runs", "Evaluate", null, () => shell.Runs.CancelAll());
            cancelAll.Enabled = () => shell.Runs.RunningCount + shell.Runs.QueuedCount > 0;
            shell.AddCommand(cancelAll);
            ShellCommand clear = new ShellCommand("eval.clear", "Clear finished runs", "Evaluate", null, () => shell.Runs.ClearFinished());
            clear.Enabled = () => shell.Runs.Runs.Count > shell.Runs.RunningCount + shell.Runs.QueuedCount;
            shell.AddCommand(clear);

            AddNavigation(shell, new ShellCommand("results.reports", "Reports", "Results", null, () => shell.Navigate(RouteIds.Reports)));
            AddNavigation(shell, new ShellCommand("results.leaderboard", "Leaderboard", "Results", null, () => shell.Navigate(RouteIds.Leaderboard)));
            AddNavigation(shell, new ShellCommand("results.compare", "Compare two reports", "Results", null, () => shell.Navigate(RouteIds.Compare)));
            AddNavigation(shell, new ShellCommand("results.trends", "Trends", "Results", null, () => shell.Navigate(RouteIds.Trends)));

            AddNavigation(shell, new ShellCommand("catalog.dimensions", "Dimensions", "Catalog", null, () => shell.Navigate(RouteIds.Dimensions)));
            AddNavigation(shell, new ShellCommand("catalog.templates", "Templates and case preview", "Catalog", null, () => shell.Navigate(RouteIds.Templates)));

            shell.AddCommand(new ShellCommand("view.sidebar", "Show or hide the sidebar", "View", "ctrl+b", () => shell.SetSidebarVisible(!shell.SidebarVisible)));
            shell.AddCommand(new ShellCommand("view.focus-sidebar", "Go to the sidebar", "View", null, () => shell.FocusSidebar()));
            shell.AddCommand(new ShellCommand("view.notifications", "Notification history", "View", null, () => _ = shell.App.ShowNotificationHistoryAsync()));
            shell.AddCommand(new ShellCommand("view.theme-dark", "Dark theme", "View", null, () => SetTheme(shell, "dark")));
            shell.AddCommand(new ShellCommand("view.theme-light", "Light theme", "View", null, () => SetTheme(shell, "light")));
            shell.AddCommand(new ShellCommand("view.theme-contrast", "High contrast theme", "View", null, () => SetTheme(shell, "high-contrast")));

            shell.AddCommand(new ShellCommand("help.keys", "Keys", "Help", "f1", () => shell.ShowHelp()));
            shell.AddCommand(new ShellCommand("help.palette", "Command palette", "Help", "ctrl+k", () => shell.ShowPalette()));
            AddNavigation(shell, new ShellCommand("help.about", "About Waffle", "Help", null, () => shell.Navigate(RouteIds.About)));
            shell.App.Bind("?", () => shell.ShowHelp());
        }

        private static void AddNavigation(WaffleTuiShell shell, ShellCommand command)
        {
            command.HideFromPalette = true;
            shell.AddCommand(command);
        }

        private static void SetTheme(WaffleTuiShell shell, string name)
        {
            shell.Context.Settings.Theme = name;
            shell.ApplyTheme(name);
            shell.Context.SaveSettings();
            shell.Notify("Theme: " + name, NotificationSeverity.Info);
        }
    }
}

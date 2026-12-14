namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Shell;
    using Waffle.Reporting;

    /// <summary>
    /// The TUI shell: routes, sidebar, menus, palette, help, keys and the report index.
    /// </summary>
    public static class ShellTests
    {
        /// <summary>
        /// Every route opens and renders with the sidebar at 120 by 40 and 80 by 24.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task EveryRouteRenders(CancellationToken token)
        {
            foreach (int[] size in new[] { new[] { 120, 40 }, new[] { 80, 24 } })
            {
                using (TuiTestHost host = new TuiTestHost(size[0], size[1], true))
                {
                    host.Shell.Reports.SetItems(Samples());
                    foreach (ShellRoute route in host.Shell.Routes)
                    {
                        host.Shell.Navigate(route.Id);
                        string frame = host.Render();
                        TuiAssert.Contains(frame, "Waffle", route.Id + " header");
                        TuiAssert.Contains(frame, "File", route.Id + " menu bar");
                        TuiAssert.True(host.Shell.CurrentRouteId == route.Id, route.Id + " is current");
                        TuiAssert.True(host.Shell.Depth == 1, route.Id + " starts at its root");
                        TuiAssert.Contains(host.Shell.Header.Location, TuiText.Plain(host.Shell.Current!.Title), route.Id + " breadcrumb");
                        if (size[0] >= 100) TuiAssert.Contains(frame, route.Title, route.Id + " in the sidebar");
                    }
                }
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// The sidebar moves with the keyboard and opens routes with Enter and a click.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task SidebarNavigation(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40, true))
            {
                host.Shell.Navigate(ShellSetup.RouteIds.Dashboard);
                host.Shell.FocusSidebar();
                host.Render();
                TuiAssert.True(host.Shell.Sidebar.HasFocus, "sidebar has focus");
                host.Press("down");
                TuiAssert.True(host.Shell.Sidebar.Highlighted!.Id == ShellSetup.RouteIds.NewEvaluation, "Down moves to the next route");
                host.Press("down");
                host.Press("enter");
                TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Runs, "Enter opens the highlighted route");

                string frame = host.Render();
                string[] lines = frame.Split('\n');
                int row = Array.FindIndex(lines, l => l.Contains("Leaderboard", StringComparison.Ordinal) && l.IndexOf("Leaderboard", StringComparison.Ordinal) < WaffleTuiShell.SidebarWidth);
                TuiAssert.True(row > 0, "Leaderboard is listed in the sidebar");
                int col = lines[row].IndexOf("Leaderboard", StringComparison.Ordinal);
                host.Backend.FeedClick(col, row);
                host.Render();
                TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Leaderboard, "a click opens the route");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Details stack on a route; Esc goes back; Esc at the root goes to the sidebar; opening a route resets it.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task RouteStacks(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40, true))
            {
                EvaluationReport report = TuiSampleData.Report();
                host.Shell.Navigate(ShellSetup.RouteIds.Reports);
                host.Shell.Show(new ReportScreen(host.Shell, report, null));
                host.Shell.Show(new DimensionDetailScreen(host.Shell, report, report.Dimensions[0]));
                host.Render();
                TuiAssert.True(host.Shell.Depth == 3, "two details on the route");
                TuiAssert.Contains(host.Shell.Breadcrumb(), report.Dimensions[0].Id, "breadcrumb names the dimension");
                host.Press("escape");
                TuiAssert.True(host.Shell.Depth == 2, "Esc goes back one screen");
                host.Press("escape");
                TuiAssert.True(host.Shell.Depth == 1, "Esc goes back to the root");
                host.Press("escape");
                TuiAssert.True(host.Shell.Sidebar.HasFocus, "Esc at the root goes to the sidebar");

                host.Shell.Show(new ReportScreen(host.Shell, report, null));
                host.Shell.Navigate(ShellSetup.RouteIds.Reports);
                TuiAssert.True(host.Shell.Depth == 1, "opening a route starts at its root");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// F10 opens the menus; Left and Right switch menus; Enter runs a command; Esc closes.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task Menus(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40, true))
            {
                host.Shell.Navigate(ShellSetup.RouteIds.Dashboard);
                string frame = host.Press("f10");
                TuiAssert.True(host.Shell.MenuOpen, "F10 opens the menu");
                TuiAssert.Contains(frame, "New evaluation", "File menu lists New evaluation");
                TuiAssert.Contains(frame, "Ctrl+N", "File menu shows the keys");
                host.Press("escape");
                TuiAssert.True(!host.Shell.MenuOpen, "Esc closes the menu");

                host.Press("f10");
                frame = host.Press("right");
                TuiAssert.Contains(frame, "Cancel all runs", "Right opens the Evaluate menu");
                for (int i = 0; i < 3; i++) host.Press("right");
                frame = host.Render();
                TuiAssert.Contains(frame, "Show or hide the sidebar", "View menu");
                host.Press("enter");
                TuiAssert.True(!host.Shell.MenuOpen, "Enter closes the menu");
                TuiAssert.True(!host.Shell.SidebarVisible, "the command ran");

                TuiAssert.True(!host.Shell.Run("eval.cancel-all"), "a disabled command does not run");
                TuiAssert.True(host.Shell.Run("view.sidebar") && host.Shell.SidebarVisible, "Run by id");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Ctrl+K opens the palette; typing filters; Enter runs the choice.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task Palette(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40, true))
            {
                host.Shell.Navigate(ShellSetup.RouteIds.Dashboard);
                string frame = host.Press("ctrl+k");
                TuiAssert.Contains(frame, "Command palette", "palette open");
                TuiAssert.True(host.App.Modals.IsActive, "palette is modal");
                host.Type("go to leader");
                host.Press("enter");
                host.Render();
                TuiAssert.True(!host.App.Modals.IsActive, "palette closed");
                TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Leaderboard, "palette opened the leaderboard");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// F1 and ? open the key help, which lists route keys; key sequences such as "g r" open routes.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task HelpAndKeys(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40, true))
            {
                host.Shell.Navigate(ShellSetup.RouteIds.Dashboard);
                host.Press("f1");
                TuiAssert.True(host.App.Modals.IsActive, "F1 opens help");
                host.Press("escape");
                TuiAssert.True(!host.App.Modals.IsActive, "Esc closes help");

                List<string> keys = host.Shell.HelpEntries().Select(e => e.Keys + " " + e.Description).ToList();
                TuiAssert.True(keys.Any(k => k.StartsWith("g r Reports", StringComparison.Ordinal)), "help lists g r");
                TuiAssert.True(keys.Any(k => k.StartsWith("Ctrl+K", StringComparison.Ordinal)), "help lists Ctrl+K");

                host.Press("g");
                host.Press("r");
                TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Reports, "g r opens Reports");
                host.Press("g");
                host.Press("l");
                TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Leaderboard, "g l opens Leaderboard");
                host.Press("ctrl+b");
                TuiAssert.True(!host.Shell.SidebarVisible, "Ctrl+B hides the sidebar");
                host.Press("ctrl+b");
                TuiAssert.True(host.Shell.SidebarVisible, "Ctrl+B shows it again");

                TuiAssert.True(ShellCommand.Label("ctrl+shift+k") == "Ctrl+Shift+K", "label with modifiers");
                TuiAssert.True(ShellCommand.Label("g r") == "g r", "label of a sequence");
                TuiAssert.True(ShellCommand.Label("f5") == "F5", "label of a function key");
                TuiAssert.True(ShellCommand.Label(null) == "", "label of nothing");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// The report index loads a folder, keeps summaries only, caches full reports, and groups by model.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ReportIndexBehaves(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40, true))
            {
                string dir = host.Context.ResultsDirectory;
                Directory.CreateDirectory(dir);
                List<EvaluationReport> reports = new List<EvaluationReport>();
                string[] models = new[] { "alpha", "beta", "alpha" };
                for (int i = 0; i < models.Length; i++)
                {
                    EvaluationReport r = TuiSampleData.Report();
                    r.RunId = "wfr_test" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    r.Subject.Model = models[i];
                    r.StartedUtc = new DateTime(2026, 1, 1 + i, 0, 0, 0, DateTimeKind.Utc);
                    r.Overall.Score = 0.5 + i * 0.1;
                    await JsonReportWriter.WriteFileAsync(r, Path.Combine(dir, "r" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ".json"), token).ConfigureAwait(false);
                    reports.Add(r);
                }
                File.WriteAllText(Path.Combine(dir, "not-a-report.json"), "{ \"hello\": 1 }");

                ReportIndex index = host.Shell.Reports;
                int changed = 0;
                index.Changed += () => changed++;
                Task load = index.RefreshAsync();
                await load.ConfigureAwait(false);
                host.Render();
                TuiAssert.True(index.Loaded && !index.Loading, "loaded");
                TuiAssert.True(changed >= 1, "Changed raised");
                TuiAssert.True(index.Items.Count == 3, "three reports, the stray file skipped: " + index.Items.Count);
                TuiAssert.True(index.Items[0].Model == "alpha" && index.Items[0].StartedUtc.Day == 3, "newest first");
                TuiAssert.True(index.Items.All(s => s.Report == null), "summaries do not hold full reports");
                TuiAssert.True(index.Items[0].Dimensions.Count == reports[0].Dimensions.Count, "dimension figures kept");
                TuiAssert.True(index.Models().SequenceEqual(new[] { "alpha", "beta" }), "models");
                TuiAssert.True(index.LatestPerModel(false).Count == 2, "latest per model");
                TuiAssert.True(index.LatestPerModel(false)[0].Model == "alpha", "best overall first");
                TuiAssert.True(index.ForModel("alpha").Count == 2 && index.ForModel("alpha")[0].StartedUtc < index.ForModel("alpha")[1].StartedUtc, "per model, oldest first");

                ReportSummary first = index.Items[0];
                EvaluationReport? full = await index.GetReportAsync(first, token).ConfigureAwait(false);
                TuiAssert.True(full != null && full.RunId == "wfr_test2", "full report read");
                host.Render();
                TuiAssert.True(index.TryGetCached(first.Path) != null, "full report cached");

                string? error = index.Delete(first);
                TuiAssert.True(error == null && !File.Exists(first.Path), "deleted from disk");
                TuiAssert.True(index.Items.Count == 2 && index.TryGetCached(first.Path) == null, "removed from the index and cache");

                EvaluationReport added = TuiSampleData.Report();
                added.Subject.Model = "gamma";
                added.StartedUtc = new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc);
                index.Add(Path.Combine(dir, "new.json"), added);
                TuiAssert.True(index.Items[0].Model == "gamma" && index.TryGetCached(Path.Combine(dir, "new.json")) != null, "Add puts a new report first and caches it");

                ReportSummary s = index.Items[0];
                TuiAssert.True(s.ComparableKey.Contains("|", StringComparison.Ordinal), "comparable key");
                TuiAssert.True(ReportSummary.DepthName(1, 1) == "quick" && ReportSummary.DepthName(3, 3) == "standard" && ReportSummary.DepthName(2, 4) == "custom", "depth names");
            }
        }

        private static List<ReportSummary> Samples()
        {
            List<ReportSummary> list = new List<ReportSummary>();
            string[] models = new[] { "alpha", "beta", "gamma" };
            for (int i = 0; i < models.Length; i++)
            {
                EvaluationReport r = TuiSampleData.Report();
                r.Subject.Model = models[i];
                r.StartedUtc = new DateTime(2026, 3, 1 + i, 0, 0, 0, DateTimeKind.Utc);
                list.Add(ReportSummary.From("/tmp/waffle-shell-test-" + models[i] + ".json", r));
            }
            return list;
        }
    }
}

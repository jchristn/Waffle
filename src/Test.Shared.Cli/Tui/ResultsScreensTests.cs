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
    using Waffle.Cli.Tui.Shell;
    using Waffle.Reporting;

    /// <summary>
    /// The results area of the TUI: Dashboard, Reports, Leaderboard, Trends and the Compare picker. Each screen renders
    /// at 120 by 40 and 80 by 24 with and without reports, handles its keys, and passes the focus audit.
    /// </summary>
    public static class ResultsScreensTests
    {
        private static readonly int[][] _Sizes = new[] { new[] { 120, 40 }, new[] { 80, 24 } };

        /// <summary>
        /// Every results screen renders at both sizes with and without reports, with a clean focus audit and no em
        /// dash.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task RenderEverySize(CancellationToken token)
        {
            string[] routes = new[] { ShellSetup.RouteIds.Dashboard, ShellSetup.RouteIds.Reports, ShellSetup.RouteIds.Leaderboard, ShellSetup.RouteIds.Trends, ShellSetup.RouteIds.Compare };
            foreach (int[] size in _Sizes)
            {
                foreach (bool data in new[] { false, true })
                {
                    foreach (string route in routes)
                    {
                        using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                        {
                            if (data) Fill(host);
                            ITuiScreen screen = host.Shell.Navigate(route);
                            string where = route + " at " + size[0] + "x" + size[1] + (data ? " with reports" : " without reports");
                            string text = host.Render();
                            TuiAssert.NoEmDash(text, where);
                            TuiAssert.True(ReferenceEquals(host.Shell.Current, screen), where + ": the route's screen must be current.");
                            host.AssertFocusClean(where);
                            if (data && route != ShellSetup.RouteIds.Dashboard) TuiAssert.Contains(text, "qwen-test", where);
                        }
                    }
                }
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// The dashboard shows the banner and how to get started with no reports, switches to the full layout when
        /// reports arrive, and opens a report from the leaderboard panel in the Reports route.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Dashboard(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    DashboardScreen dash = (DashboardScreen)host.Shell.Navigate(ShellSetup.RouteIds.Dashboard);
                    string text = host.Render();
                    TuiAssert.True(dash.IsEmpty, "The dashboard must start empty.");
                    TuiAssert.Contains(text, "Get started", "Dashboard empty state");
                    TuiAssert.Contains(text, "No reports in ." + System.IO.Path.DirectorySeparatorChar + "results yet.", "Dashboard empty state");
                    TuiAssert.Contains(text, "Ctrl+N", "Dashboard empty state");
                    TuiAssert.Contains(text, "Open report file", "Dashboard empty actions");
                    host.AssertFocusClean("Dashboard empty");

                    Fill(host);
                    text = host.Render();
                    TuiAssert.True(!dash.IsEmpty, "Reports must switch the dashboard to the full layout.");
                    TuiAssert.True(ReferenceEquals(host.Shell.Current, dash), "The dashboard must stay current after the switch.");
                    TuiAssert.Contains(text, "Reports 7", "Dashboard KPI strip");
                    TuiAssert.Contains(text, "Models 3", "Dashboard KPI strip");
                    TuiAssert.Contains(text, "Best gemma-mini 0.88", "Dashboard KPI strip");
                    TuiAssert.Contains(text, "Leaderboard (g l)", "Dashboard leaderboard");
                    TuiAssert.Contains(text, "llama-small", "Dashboard leaderboard");
                    TuiAssert.Contains(text, "2026-12-12 09:30", "Dashboard recent reports");
                    TuiAssert.True(dash.Top.RowCount == 3, "Three models on the leaderboard expected, got " + dash.Top.RowCount + ".");
                    TuiAssert.True(dash.Recent.RowCount == 7, "Seven recent reports expected.");
                    TuiAssert.True(dash.Weakest.Count == 2 && dash.Weakest[0].Key == "instructions", "Instructions must be the weakest dimension.");
                    if (size[0] >= 100) TuiAssert.Contains(text, "Weakest dimensions", "Dashboard weakest dimensions");
                    host.AssertFocusClean("Dashboard with reports");

                    host.Press("enter");
                    await dash.Pending.ConfigureAwait(false);
                    text = host.Render();
                    TuiAssert.True(host.Shell.Current is ReportScreen, "Enter on the leaderboard must open the report.");
                    TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Reports, "The report must open in the Reports route.");
                    TuiAssert.Contains(text, "gemma-mini", "Opened report");
                    TuiAssert.True(host.Shell.Back(), "Back from the report must reach the reports list.");
                    TuiAssert.True(host.Shell.Current is ReportsScreen, "Back must show the reports list.");
                }
            }

            using (TuiTestHost host = new TuiTestHost())
            {
                Fill(host);
                DashboardScreen dash = (DashboardScreen)host.Shell.Navigate(ShellSetup.RouteIds.Dashboard);
                host.Render();
                host.Press("tab");
                host.Press("down");
                host.Press("enter");
                TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Reports, "The Reports quick action must open Reports, got " + host.Shell.CurrentRouteId + ".");
                TuiAssert.True(dash.Actions.Items.Count == 6, "Six quick actions expected.");
            }
        }

        /// <summary>
        /// Reports: filter, sort, mark, open, compare, export, delete and the screen keys in help.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Reports(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    Fill(host);
                    ReportsScreen screen = (ReportsScreen)host.Shell.Navigate(ShellSetup.RouteIds.Reports);
                    string text = host.Render();
                    TuiAssert.True(screen.Rows.Count == 7, "Seven reports expected.");
                    TuiAssert.Contains(text, "7 of 7, by date desc", "Reports status");
                    TuiAssert.True(screen.Rows[0].StartedUtc.Day == 12, "Newest first expected.");

                    host.Press("/");
                    TuiAssert.True(screen.Filter.IsFocused, "/ must focus the filter.");
                    text = host.Type("llama");
                    TuiAssert.True(screen.Rows.Count == 2, "The filter must keep the two llama reports, got " + screen.Rows.Count + ".");
                    TuiAssert.Contains(text, "2 of 7", "Reports status after filter");
                    host.Press("escape");
                    TuiAssert.True(!screen.Filter.IsFocused && screen.Filter.Value.Length == 0, "Esc must clear the filter and leave it.");
                    TuiAssert.True(screen.Rows.Count == 7, "Clearing the filter must show every report.");
                    TuiAssert.True(host.Shell.Current is ReportsScreen, "Esc in the filter must not leave the screen.");

                    host.Press("s");
                    TuiAssert.True(screen.SortName == "model", "s must sort by model, got " + screen.SortName + ".");
                    host.Press("s");
                    TuiAssert.True(screen.SortName == "overall" && screen.Descending, "The second s must sort by overall, descending.");
                    TuiAssert.True(screen.Rows[0].Model == "gemma-mini", "The best report must come first.");
                    host.Press("shift+s");
                    TuiAssert.True(!screen.Descending && screen.Rows[0].Model == "llama-small", "Shift+S must reverse the sort.");

                    host.Press("space");
                    host.Press("down");
                    text = host.Press("space");
                    TuiAssert.True(screen.Table.MarkedCount == 2, "Space must mark two reports, got " + screen.Table.MarkedCount + ".");
                    TuiAssert.Contains(text, "2 marked", "Reports status after marking");
                    host.Press("c");
                    await screen.Pending.ConfigureAwait(false);
                    host.Render();
                    TuiAssert.True(host.Shell.Current is CompareScreen, "c with two marked reports must compare them.");
                    host.Shell.Back();

                    host.Press("home");
                    host.Press("enter");
                    await screen.Pending.ConfigureAwait(false);
                    host.Render();
                    TuiAssert.True(host.Shell.Current is ReportScreen, "Enter must open the report.");
                    host.Shell.Back();
                    TuiAssert.True(ReferenceEquals(host.Shell.Current, screen), "Back must return to the list.");
                    host.AssertFocusClean("Reports after keys");
                }
            }

            using (TuiTestHost host = new TuiTestHost())
            {
                Fill(host);
                ReportsScreen screen = (ReportsScreen)host.Shell.Navigate(ShellSetup.RouteIds.Reports);
                host.Render();
                ReportSummary first = screen.Rows[0];
                host.Press("e");
                await screen.Pending.ConfigureAwait(false);
                TuiAssert.True(File.Exists(ResultsActions.MarkdownPath(first)), "e must write the Markdown report.");
                TuiAssert.True(File.ReadAllText(ResultsActions.MarkdownPath(first)).Contains("qwen-test", StringComparison.Ordinal), "The Markdown must name the model.");

                int deleted = screen.DeleteNow(new List<ReportSummary> { first });
                host.Render();
                TuiAssert.True(deleted == 1 && host.Shell.Reports.Items.Count == 6 && screen.Rows.Count == 6, "Delete must remove the report from the index and the list.");
                TuiAssert.True(!File.Exists(ResultsActions.MarkdownPath(first)), "Delete must remove the Markdown file.");

                host.Press("t");
                TuiAssert.True(host.Shell.CurrentRouteId == ShellSetup.RouteIds.Trends && host.Shell.Current is TrendsScreen, "t must open Trends.");
                TuiAssert.True(((TrendsScreen)host.Shell.Current!).Model == screen.Table.SelectedRow!.Model, "Trends must show the selected model.");

                ReportsScreen again = (ReportsScreen)host.Shell.Navigate(ShellSetup.RouteIds.Reports);
                List<string> help = host.Shell.HelpEntries().Select(e => e.Description).ToList();
                TuiAssert.True(help.Any(d => d.StartsWith("Sort by date", StringComparison.Ordinal)), "Help must list the screen keys.");
                TuiAssert.True(again.ScreenKeys().Count >= 9, "Every Reports key must be in help.");
            }
        }

        /// <summary>
        /// Leaderboard: ranking, sort by dimension, comparable only, incomplete, heat map and opening a dimension.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Leaderboard(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    Fill(host);
                    LeaderboardScreen screen = (LeaderboardScreen)host.Shell.Navigate(ShellSetup.RouteIds.Leaderboard);
                    string text = host.Render();
                    TuiAssert.True(screen.Rows.Count == 3, "Three models expected.");
                    TuiAssert.True(screen.Rows[0].Model == "gemma-mini" && screen.Rows[2].Model == "llama-small", "Ranked by overall expected.");
                    TuiAssert.True(screen.Rows[2].StartedUtc.Day == 6, "The incomplete report must be left out by default.");
                    TuiAssert.Contains(text, "Settings differ", "Leaderboard warning");
                    TuiAssert.Contains(text, "Sorted by overall", "Leaderboard sort");
                    TuiAssert.Contains(text, "No model qualifies for a rank", "Leaderboard without ranks");
                    TuiAssert.True(screen.Rows.All(r => screen.RankText(r) == "-" && screen.Note(r).Length > 0), "Each model without a rank needs a reason.");
                    TuiAssert.True(screen.Map.Rows == 3 && screen.Map.Columns == 3, "The heat map must have 3 models by overall and 2 dimensions.");
                    TuiAssert.True(screen.Dimensions.SequenceEqual(new[] { "instructions", "context" }), "Dimensions in report order expected.");

                    host.Press("s");
                    TuiAssert.True(screen.SortName == "instructions", "s must sort by the first dimension.");
                    host.Press("s");
                    TuiAssert.True(screen.SortName == "context" && screen.Rows[0].Model == "qwen-test", "Sorting by context must put qwen-test first.");
                    host.Press("shift+s");
                    TuiAssert.True(screen.SortName == "instructions", "Shift+S must go back one sort.");
                    host.Press("s");
                    host.Press("s");
                    TuiAssert.True(screen.SortName == "overall", "Sorting wraps to overall.");

                    text = host.Press("a");
                    TuiAssert.True(screen.ComparableOnly && screen.Rows.Count == 2 && screen.Rows.All(r => r.Seed == 1234), "a must keep only the reports that compare.");
                    TuiAssert.Contains(text, "same seed", "Leaderboard comparable only");
                    host.Press("a");
                    host.Press("i");
                    TuiAssert.True(!screen.CompleteOnly && screen.Rows.Any(r => !r.Complete), "i must include the incomplete report.");
                    host.Press("i");

                    host.Press("enter");
                    await screen.Pending.ConfigureAwait(false);
                    host.Render();
                    TuiAssert.True(host.Shell.Current is ReportScreen, "Enter on the ranking must open the report.");
                    host.Shell.Back();

                    host.Press("tab");
                    host.Press("right");
                    host.Press("down");
                    host.Press("enter");
                    await screen.Pending.ConfigureAwait(false);
                    text = host.Render();
                    TuiAssert.True(host.Shell.Current is DimensionDetailScreen, "Enter on a heat map cell must open the dimension.");
                    TuiAssert.Contains(text, "instructions", "Opened dimension");
                    host.Shell.Back();
                    host.AssertFocusClean("Leaderboard after keys");
                }
            }
        }

        /// <summary>
        /// The leaderboard reads the reports that the list does not keep, and names one that is gone.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task LeaderboardFiles(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(120, 40))
            {
                List<ReportSummary> list = ResultsSampleData.Summaries(host.Directory);
                foreach (ReportSummary s in list.Where(s => s.Model != "llama-small")) await JsonReportWriter.WriteFileAsync(s.Report!, s.Path, token).ConfigureAwait(false);
                foreach (ReportSummary s in list) s.Report = null;
                host.Shell.Reports.SetItems(list);
                LeaderboardScreen screen = (LeaderboardScreen)host.Shell.Navigate(ShellSetup.RouteIds.Leaderboard);
                await screen.Reading.ConfigureAwait(false);
                TuiAssert.True(!host.Render().Contains("Reading the reports", StringComparison.Ordinal), "The reports are read.");
                TuiAssert.True(screen.Note(screen.Rows.Single(r => r.Model == "llama-small")) == "The report cannot be read.", "A report that is gone must be named.");
                TuiAssert.True(screen.Rows.Where(r => r.Model != "llama-small").All(r => screen.Note(r).Contains("trial", StringComparison.Ordinal) || screen.Note(r).Contains("case", StringComparison.Ordinal) || screen.Note(r).Contains("Dimensions", StringComparison.Ordinal)), "The reasons come from the files.");
            }
        }

        /// <summary>
        /// Trends: newest model first, pick a model, add a dimension, open a report at that dimension.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Trends(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    Fill(host);
                    TrendsScreen screen = (TrendsScreen)host.Shell.Navigate(ShellSetup.RouteIds.Trends);
                    string text = host.Render();
                    TuiAssert.True(screen.Model == "qwen-test", "The model of the newest report must be shown first, got " + screen.Model + ".");
                    TuiAssert.True(screen.Table.RowCount == 4 && screen.Chart.Count == 4, "Four qwen-test reports expected in the table and the chart.");
                    TuiAssert.Contains(text, "0.71 to 0.82 (+0.11)", "Trends summary");
                    TuiAssert.Contains(text, "Trends: qwen-test", "Trends header");

                    host.Press("d");
                    text = host.Render();
                    TuiAssert.True(screen.Dimension == "instructions", "d must add the first dimension.");
                    TuiAssert.True(screen.Chart.Series.Count == 1, "The dimension must be drawn as a second series.");
                    host.Press("shift+d");
                    TuiAssert.True(screen.Dimension == null, "Shift+D must go back to overall only.");
                    host.Press("d");

                    host.Press("up");
                    TuiAssert.True(screen.Model == "llama-small", "Up must pick the model above, got " + screen.Model + ".");
                    TuiAssert.True(screen.Table.RowCount == 2, "Two llama-small reports expected.");
                    TuiAssert.True(screen.Dimension == "instructions", "The dimension must stay when the model changes.");

                    host.Press("enter");
                    host.Press("enter");
                    await screen.Pending.ConfigureAwait(false);
                    text = host.Render();
                    TuiAssert.True(host.Shell.Current is DimensionDetailScreen, "Enter on a report must open it at the chosen dimension.");
                    host.Shell.Back();
                    host.AssertFocusClean("Trends after keys");
                }
            }

            using (TuiTestHost host = new TuiTestHost())
            {
                TrendsScreen screen = (TrendsScreen)host.Shell.Navigate(ShellSetup.RouteIds.Trends);
                string text = host.Render();
                TuiAssert.True(screen.Model == null, "No model without reports.");
                TuiAssert.Contains(text, "No reports yet", "Trends empty state");
                host.Press("d");
                host.Press("enter");
                host.AssertFocusClean("Trends empty");
            }
        }

        /// <summary>
        /// Compare picker: pick a baseline, the candidate moves to a comparable report, pick it and compare; filter,
        /// swap and Esc to clear picks.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ComparePicker(CancellationToken token)
        {
            foreach (int[] size in _Sizes)
            {
                using (TuiTestHost host = new TuiTestHost(size[0], size[1]))
                {
                    Fill(host);
                    ComparePickerScreen screen = (ComparePickerScreen)host.Shell.Navigate(ShellSetup.RouteIds.Compare);
                    string text = host.Render();
                    TuiAssert.Contains(text, "Baseline (pick one)", "Compare picker status");

                    host.Press("/");
                    host.Type("qwen");
                    TuiAssert.True(screen.Rows.Count == 4, "The filter must keep the four qwen-test reports.");
                    host.Press("enter");
                    TuiAssert.True(!screen.Filter.IsFocused, "Enter in the filter must return to the lists.");

                    host.Press("down");
                    text = host.Press("enter");
                    TuiAssert.True(screen.Baseline != null && screen.Baseline.StartedUtc.Day == 8, "Enter must pick the baseline.");
                    TuiAssert.Contains(text, "Baseline qwen-test", "Compare picker status");
                    TuiAssert.True(screen.Candidates.SelectedRow != null && screen.Candidates.SelectedRow.StartedUtc.Day == 12, "The candidate list must move to a comparable report.");

                    host.Press("escape");
                    TuiAssert.True(screen.Baseline == null, "Esc must clear the baseline pick.");
                    TuiAssert.True(host.Shell.Current is ComparePickerScreen, "Esc with a pick must stay on the screen.");

                    host.Press("enter");
                    host.Press("enter");
                    await screen.Pending.ConfigureAwait(false);
                    text = host.Render();
                    TuiAssert.True(host.Shell.Current is CompareScreen, "Picking the candidate must show the comparison.");
                    TuiAssert.Contains(text, "RESULT", "Comparison");
                    host.Shell.Back();
                    TuiAssert.True(screen.Baseline != null && screen.Candidate != null, "The picks must stay after Back.");
                    host.Press("x");
                    TuiAssert.True(screen.Baseline!.StartedUtc.Day == 12 && screen.Candidate!.StartedUtc.Day == 8, "x must swap the picks.");
                    host.AssertFocusClean("Compare picker after keys");
                }
            }

            using (TuiTestHost host = new TuiTestHost(80, 24))
            {
                ComparePickerScreen screen = (ComparePickerScreen)host.Shell.Navigate(ShellSetup.RouteIds.Compare);
                host.Render();
                host.Press("c");
                host.Press("enter");
                TuiAssert.True(screen.Baseline == null && host.Shell.Current is ComparePickerScreen, "Nothing to pick without reports.");
            }
        }

        /// <summary>
        /// Screens follow the report index: a report added while a screen is shown appears without reopening it,
        /// and screens that are no longer shown stop listening.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task FollowIndex(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                ReportsScreen reports = (ReportsScreen)host.Shell.Navigate(ShellSetup.RouteIds.Reports);
                host.Render();
                TuiAssert.True(reports.Rows.Count == 0, "No reports at first.");
                host.Shell.Reports.Add(Path.Combine(host.Directory, "new.json"), ResultsSampleData.Report("phi-tiny", 13, 0.8, 0.8, 1234, true));
                string text = host.Render();
                TuiAssert.True(reports.Rows.Count == 1, "The added report must appear.");
                TuiAssert.Contains(text, "phi-tiny", "Reports after Add");

                LeaderboardScreen board = (LeaderboardScreen)host.Shell.Navigate(ShellSetup.RouteIds.Leaderboard);
                Fill(host);
                host.Render();
                TuiAssert.True(board.Rows.Count == 3, "The leaderboard must follow the index.");
                TuiAssert.True(reports.Rows.Count == 1, "A screen that is no longer shown must stop following the index.");
            }
            return Task.CompletedTask;
        }

        private static void Fill(TuiTestHost host)
        {
            host.Shell.Reports.CacheSize = 20;
            host.Shell.Reports.SetItems(ResultsSampleData.Summaries(host.Directory));
        }
    }
}

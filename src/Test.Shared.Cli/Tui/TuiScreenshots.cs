namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Waffle;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Comparison;
    using Waffle.Reporting;

    /// <summary>
    /// Writes ANSI captures of the main TUI screens for the README screenshots. Runs only when WAFFLE_SCREENSHOTS
    /// names "outDir;baseline.json;candidate.json"; otherwise the case is skipped. Convert the captures to SVG with
    /// assets/screenshots/ansi2svg.py.
    /// </summary>
    public static class TuiScreenshots
    {
        /// <summary>
        /// Environment variable that enables the case.
        /// </summary>
        public const string Variable = "WAFFLE_SCREENSHOTS";

        /// <summary>
        /// Skip reason, or null when the variable is set.
        /// </summary>
        public static string? SkipReason
        {
            get { return String.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)) ? "set " + Variable + " to write README screenshots" : null; }
        }

        /// <summary>
        /// Write the captures.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task WriteAsync(CancellationToken token)
        {
            string[] parts = (Environment.GetEnvironmentVariable(Variable) ?? "").Split(';');
            if (parts.Length != 3) throw new InvalidOperationException(Variable + " must be \"outDir;baseline.json;candidate.json\".");
            string outDir = parts[0];
            Directory.CreateDirectory(outDir);
            EvaluationReport baseline = await JsonReportWriter.ReadFileAsync(parts[1], token).ConfigureAwait(false);
            EvaluationReport candidate = await JsonReportWriter.ReadFileAsync(parts[2], token).ConfigureAwait(false);

            using (TuiTestHost host = new TuiTestHost(120, 36, true))
            {
                host.Shell.Reports.SetItems(new List<ReportSummary> { ReportSummary.From(Path.GetFileName(parts[1]), baseline), ReportSummary.From(Path.GetFileName(parts[2]), candidate) });
                host.Shell.Navigate(Waffle.Cli.Tui.Shell.ShellSetup.RouteIds.Dashboard);
                Write(outDir, "home", host.RenderAnsi());

                host.Shell.Navigate(Waffle.Cli.Tui.Shell.ShellSetup.RouteIds.Leaderboard);
                host.Press("i");
                Write(outDir, "leaderboard", host.RenderAnsi());

                host.Shell.Navigate(Waffle.Cli.Tui.Shell.ShellSetup.RouteIds.Reports);
                Write(outDir, "reports", host.RenderAnsi());

                host.Show(new ReportScreen(host.Shell, baseline, parts[1]));
                Write(outDir, "report", host.RenderAnsi());

                DimensionResult weakest = baseline.Dimensions.Where(d => d.Score != null).OrderBy(d => d.Score).First();
                host.Show(new DimensionDetailScreen(host.Shell, baseline, weakest));
                Write(outDir, "dimension", host.RenderAnsi());

                CaseResult failed = baseline.Cases.Where(c => c.Score != null && c.Trials.Any(t => t.TranscriptRef != null)).OrderBy(c => c.Score).First();
                host.Show(new CaseDetailScreen(host.Shell, baseline, failed));
                Write(outDir, "case", host.RenderAnsi());

                host.Shell.Navigate(Waffle.Cli.Tui.Shell.ShellSetup.RouteIds.Compare);
                ComparisonReport cmp = ReportComparer.Compare(candidate, baseline, new ComparisonOptions { AllowPartial = true });
                host.Show(new CompareScreen(host.Shell, cmp));
                Write(outDir, "compare", host.RenderAnsi());

                TemplatesScreen templates = (TemplatesScreen)host.Shell.Navigate(Waffle.Cli.Tui.Shell.ShellSetup.RouteIds.Templates);
                await SettleAsync(host, templates.Loading, token).ConfigureAwait(false);
                if (!templates.SelectTemplate("reasoning.arithmetic.multistep") || !templates.Generate())
                    throw new InvalidOperationException("The template preview did not start.");
                await SettleAsync(host, templates.Generating, token).ConfigureAwait(false);
                templates.Tabs.Activate(1);
                Write(outDir, "templates", host.RenderAnsi());

                string folder = Path.Combine(host.Directory, "my-suites");
                Directory.CreateDirectory(folder);
                host.Context.Settings.SuiteDirectories = new List<string> { folder };
                await Waffle.Cli.Tui.Screens.TemplateEditing.NewAsync(host.Shell, "reasoning").ConfigureAwait(false);
                DateTime deadline = DateTime.UtcNow.AddSeconds(30);
                while (!(host.Shell.Current is TemplateEditorScreen editor && editor.CheckIsCurrent))
                {
                    if (DateTime.UtcNow > deadline) throw new TimeoutException("The template editor did not check its template.");
                    host.Render();
                    await Task.Delay(20, token).ConfigureAwait(false);
                }
                TemplateEditorScreen opened = (TemplateEditorScreen)host.Shell.Current!;
                opened.Editor.GoTo(8, 0);
                opened.Tabs.Activate(3);
                Write(outDir, "editor", host.RenderAnsi());
            }
        }

        private static async Task SettleAsync(TuiTestHost host, Task task, CancellationToken token)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(30);
            while (!task.IsCompleted)
            {
                if (DateTime.UtcNow > deadline) throw new TimeoutException("The screen did not finish loading.");
                host.Render();
                await Task.Delay(20, token).ConfigureAwait(false);
            }
            await task.ConfigureAwait(false);
            host.Render();
        }

        private static void Write(string dir, string name, IReadOnlyList<string> lines)
        {
            File.WriteAllText(Path.Combine(dir, name + ".ansi"), String.Join("\n", lines) + "\n");
        }
    }
}

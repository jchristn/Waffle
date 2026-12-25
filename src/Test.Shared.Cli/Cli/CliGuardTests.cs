namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cli;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Console;
    using Waffle.Cli.Profiles;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Catalog;
    using Waffle.Cli.Tui.Editor;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Shell;
    using Waffle.Cli.Tui.Widgets;

    /// <summary>
    /// Properties and parameters of the tool: null, values below and above the limits, and the limits themselves.
    /// </summary>
    public static class CliGuardTests
    {
        private const string _Suite = "Cli-Guards";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "CLI: checks of properties and parameters", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NullProperties", "No property that must not be null accepts null", NullPropertiesAsync),
                new TestCaseDescriptor(_Suite, "NullParameters", "No public method accepts null where it is not allowed", NullParametersAsync),
                new TestCaseDescriptor(_Suite, "Refused", "Settings take their limits and refuse what is beyond", RefusedAsync),
                new TestCaseDescriptor(_Suite, "Clamped", "Counts, sizes and scores from outside are clamped to their limits", ClampedAsync),
                new TestCaseDescriptor(_Suite, "NullItems", "Lists refuse null items", NullItemsAsync),
                new TestCaseDescriptor(_Suite, "Files", "Settings and profile files with bad values are handled like damaged files", FilesAsync)
            });
        }

        private static Task NullPropertiesAsync(CancellationToken token)
        {
            int tried;
            List<string> bad = NullSweep.Properties(typeof(CliEnvironment).Assembly, out tried);
            CliHarness.Assert(bad.Count < 1 && tried > 90, bad.Count + " of " + tried + ": " + String.Join("\n", bad));
            return Task.CompletedTask;
        }

        private static Task NullParametersAsync(CancellationToken token)
        {
            int tried;
            List<string> bad = NullSweep.Parameters(typeof(CliEnvironment).Assembly, m => m.Name == "Main", out tried);
            CliHarness.Assert(bad.Count < 1 && tried > 300, bad.Count + " of " + tried + ": " + String.Join("\n", bad));
            return Task.CompletedTask;
        }

        private static Task RefusedAsync(CancellationToken token)
        {
            Refuses("draft concurrency", 1, 64, v => new EvaluationDraft { Concurrency = v }.Concurrency);
            Refuses("schema version", 1, 1000, v => new ProfileFile { SchemaVersion = v }.SchemaVersion);
            using (Tui.TuiTestHost host = new Tui.TuiTestHost())
            {
                LiveRunScreen live = new LiveRunScreen(host.Shell, new RunHandle(1, new EvaluationDraft { Model = "m" }));
                Refuses("timeline", 1, 100000, v => live.MaxTimelineEntries = v, () => live.MaxTimelineEntries);
                Refuses("reports", 1, 1000000, v => host.Shell.Reports.MaxReports = v, () => host.Shell.Reports.MaxReports);
                Refuses("cache", 1, 10000, v => host.Shell.Reports.CacheSize = v, () => host.Shell.Reports.CacheSize);
                Throws("menu -1", () => host.Shell.OpenMenu(-1));
                Throws("menu above the last", () => host.Shell.OpenMenu(WaffleTuiShell.MenuTitles.Count));
                host.Shell.OpenMenu(WaffleTuiShell.MenuTitles.Count - 1);
            }
            int width = WaffleTuiApp.MinimumWidth;
            int height = WaffleTuiApp.MinimumHeight;
            TimeSpan timeout = ConnectionProbe.Timeout;
            Throws("width 0", () => WaffleTuiApp.MinimumWidth = 0);
            Throws("width 10001", () => WaffleTuiApp.MinimumWidth = 10001);
            Throws("height 0", () => WaffleTuiApp.MinimumHeight = 0);
            Throws("height 10001", () => WaffleTuiApp.MinimumHeight = 10001);
            Throws("timeout 0", () => ConnectionProbe.Timeout = TimeSpan.Zero);
            Throws("timeout above an hour", () => ConnectionProbe.Timeout = TimeSpan.FromHours(1) + TimeSpan.FromTicks(1));
            CliHarness.Assert(WaffleTuiApp.MinimumWidth == width && WaffleTuiApp.MinimumHeight == height && ConnectionProbe.Timeout == timeout, "a refused value changes nothing");
            foreach (decimal? cost in new decimal?[] { null, 0m, 1000000000m }) CliHarness.Assert(new EvaluationDraft { MaxCostUsd = cost }.MaxCostUsd == cost, "cost " + cost);
            Throws("cost below 0", () => new EvaluationDraft { MaxCostUsd = -0.01m });
            Throws("cost above the limit", () => new EvaluationDraft { MaxCostUsd = 1000000000.01m });
            foreach (double limit in new double[] { 0, 1 })
            {
                ComplianceBar bar = new ComplianceBar { StrongThreshold = limit, WeakThreshold = limit };
                CliHarness.Assert(bar.StrongThreshold == limit && bar.WeakThreshold == limit, "threshold " + limit);
                ComplianceBar.ToStyledText(0.5, null, null, 0, limit, limit);
            }
            foreach (double wrong in new double[] { -0.001, 1.001, Double.NaN, Double.PositiveInfinity })
            {
                Throws("strong " + wrong, () => new ComplianceBar { StrongThreshold = wrong });
                Throws("weak " + wrong, () => new ComplianceBar { WeakThreshold = wrong });
                Throws("strong parameter " + wrong, () => ComplianceBar.ToStyledText(0.5, null, null, 10, wrong, 0.5));
                Throws("weak parameter " + wrong, () => ComplianceBar.ToStyledText(0.5, null, null, 10, 0.5, wrong));
            }
            foreach (double wrong in new double[] { Double.NaN, Double.PositiveInfinity, Double.NegativeInfinity })
            {
                Throws("option minimum " + wrong, () => new OptionDefinition { Min = wrong });
                Throws("option maximum " + wrong, () => new OptionDefinition { Max = wrong });
            }
            Throws("option limits in the wrong order", () => OptionDefinition.Num("--n", OptionKindEnum.Int, "<n>", "help", 2, 1));
            CliHarness.Assert(OptionDefinition.Num("--n", OptionKindEnum.Int, "<n>", "help", 1, 1).Max == 1 && OptionDefinition.Num("--n", OptionKindEnum.Int, "<n>", "help", null, null).Min == null, "equal and missing limits");
            Throws("positionals -1", () => ArgumentParser.Parse(Array.Empty<string>(), Array.Empty<OptionDefinition>(), -1));
            ArgumentParser.Parse(Array.Empty<string>(), Array.Empty<OptionDefinition>(), 0);
            Throws("run id -1", () => new RunHandle(-1, new EvaluationDraft()));
            CliHarness.Assert(new RunHandle(0, new EvaluationDraft()).Id == 0, "run id 0");
            return Task.CompletedTask;
        }

        private static Task ClampedAsync(CancellationToken token)
        {
            Clamps("terminal", 1, 10000, v => new CliEnvironment { TerminalWidth = v }.TerminalWidth!.Value);
            CliHarness.Assert(new CliEnvironment { TerminalWidth = null }.TerminalWidth == null, "an unknown terminal");
            Clamps("table", 1, 10000, v => new TableRenderOptions { Width = v }.Width);
            Clamps("runs at once", 1, 8, v => new CliSettings { RunConcurrency = v }.RunConcurrency);
            Clamps("variant", 0, null, v => new CasePreview { Variant = v }.Variant);
            Clamps("sub-dimensions", 0, null, v => new DimensionRow { SubDimensions = v }.SubDimensions);
            Clamps("templates", 0, null, v => new DimensionRow { Templates = v }.Templates);
            Clamps("dimension cases", 0, null, v => new DimensionSummary { Cases = v }.Cases);
            Clamps("report cases", 0, null, v => new ReportSummary { Cases = v }.Cases);
            Clamps("distinct cases", 0, null, v => new TemplateCheck { DistinctCases = v }.DistinctCases);
            Clamps("checked cases", 0, null, v => new TemplateCheck { Cases = v }.Cases);
            Clamps("line", 0, null, v => new TemplateProblem { Line = v }.Line);
            Clamps("column", 0, null, v => new TemplateProblem { Column = v }.Column);
            Clamps("index", 0, null, v => new TemplateSpan { Index = v }.Index);
            Clamps("start", 0, null, v => new TemplateSpan { Start = v }.Start);
            Clamps("end", 0, null, v => new TemplateSpan { End = v }.End);
            Clamps("id start", -1, null, v => new TemplateSpan { IdStart = v }.IdStart);
            Clamps("id end", -1, null, v => new TemplateSpan { IdEnd = v }.IdEnd);
            Clamps("menu", -1, null, v => new MenuBarView { OpenIndex = v }.OpenIndex);
            Clamps("caret row", 0, null, v => new CodeEditorState { Row = v }.Row);
            Clamps("caret column", 0, null, v => new CodeEditorState { Column = v }.Column);
            Clamps("trial", 1, null, v => new CheckRow { Trial = v }.Trial);
            Clamps("latency", 0, null, v => (int)new ConnectionCheck { LatencyMs = v }.LatencyMs);
            Clamps("version", 1, null, v => SuiteFileText.Parse(SuiteFileText.Parse("{\"version\": 7, \"templates\": []}").WithVersion(v)).Version!.Value);
            CliHarness.Assert(new ReportSummary { Duration = TimeSpan.FromTicks(-1) }.Duration == TimeSpan.Zero && new ReportSummary { Duration = TimeSpan.MaxValue }.Duration == TimeSpan.MaxValue, "duration");
            foreach (Func<double?, double?> set in new Func<double?, double?>[]
            {
                v => new DimensionSummary { Score = v }.Score, v => new DimensionSummary { Low = v }.Low, v => new DimensionSummary { High = v }.High, v => new ReportSummary { Overall = v }.Overall, v => new ReportSummary { OverallLow = v }.OverallLow,
                v => new ReportSummary { OverallHigh = v }.OverallHigh, v => new ComplianceBar { Score = v }.Score, v => new ComplianceBar { Low = v }.Low, v => new ComplianceBar { High = v }.High, v => new ComplianceBar(v, null, null).Score,
                v => new ComplianceBar(null, v, null).Low, v => new ComplianceBar(null, null, v).High
            })
                CliHarness.Assert(set(-0.1) == 0 && set(0) == 0 && set(0.5) == 0.5 && set(1) == 1 && set(1.1) == 1 && set(null) == null && set(Double.NaN) == null, "a score");
            return Task.CompletedTask;
        }

        private static Task NullItemsAsync(CancellationToken token)
        {
            Throws("suite folders", () => new CliSettings { SuiteDirectories = new List<string> { null! } });
            Throws("draft folders", () => new EvaluationDraft { SuiteDirectories = new List<string> { null! } });
            Throws("selection", () => new EvaluationDraft { Selection = new List<string> { "a", null! } });
            Throws("nodes", () => new CatalogNode { Children = new List<CatalogNode> { null! } });
            Throws("dimensions", () => new ReportSummary { Dimensions = new List<DimensionSummary> { null! } });
            Throws("warnings", () => new ConnectionCheck { Warnings = new List<string> { null! } });
            CliHarness.Assert(new CliSettings { SuiteDirectories = new List<string>() }.SuiteDirectories.Count == 0, "an empty list");
            return Task.CompletedTask;
        }

        private static Task FilesAsync(CancellationToken token)
        {
            string dir = CliHarness.TempDir();
            CliSettingsStore settings = new CliSettingsStore(dir);
            File.WriteAllText(settings.FilePath, "{\"theme\":\"dark\",\"runConcurrency\":99}");
            CliHarness.Assert(settings.Load().RunConcurrency == 8 && settings.Load().Theme == "dark", "a number above the limit is clamped");
            foreach (string bad in new string[] { "{\"theme\":null}", "{\"suiteDirectories\":null}", "{\"suiteDirectories\":[null]}", "{" })
            {
                File.WriteAllText(settings.FilePath, bad);
                CliHarness.Assert(settings.Load().Theme == "default", "defaults for " + bad);
            }
            ProfileStore profiles = new ProfileStore(dir);
            foreach (string bad in new string[] { "{\"profiles\":null}", "{\"schemaVersion\":0}", "{" })
            {
                File.WriteAllText(profiles.FilePath, bad);
                bool refused = false;
                try
                {
                    profiles.Get("x");
                }
                catch (InvalidDataException e)
                {
                    refused = e.Message.Contains(profiles.FilePath, StringComparison.Ordinal);
                }
                CliHarness.Assert(refused, "a clear error for " + bad);
            }
            return Task.CompletedTask;
        }

        private static void Refuses(string what, int min, int max, Func<int, int> set)
        {
            CliHarness.Assert(set(min) == min && set(max) == max, what + ": the limits");
            Throws(what + " below", () => set(min - 1));
            Throws(what + " above", () => set(max + 1));
        }

        private static void Refuses(string what, int min, int max, Action<int> set, Func<int> get)
        {
            Refuses(what, min, max, v =>
            {
                set(v);
                return get();
            });
        }

        private static void Clamps(string what, int min, int? max, Func<int, int> set)
        {
            CliHarness.Assert(set(min) == min && set(min - 1) == min && set(-1000) == min, what + ": the lower limit");
            int top = max ?? Int32.MaxValue;
            CliHarness.Assert(set(top) == top && (max == null || set(top + 1) == top), what + ": the upper limit");
        }

        private static void Throws(string what, Action bad)
        {
            try
            {
                bad();
            }
            catch (ArgumentException)
            {
                return;
            }
            throw new InvalidOperationException(what + " was accepted");
        }
    }
}

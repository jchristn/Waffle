namespace Test.Shared
{
    using System.Collections.Generic;
    using Test.Shared.Tui;
    using Touchstone.Core;

    /// <summary>
    /// Aggregates the TUI test suites.
    /// </summary>
    public static class TuiSuites
    {
        /// <summary>
        /// Every suite of this group, with fresh descriptors.
        /// </summary>
        /// <returns>Suites.</returns>
        public static List<TestSuiteDescriptor> All()
        {
            return new List<TestSuiteDescriptor>
            {
                new TestSuiteDescriptor(
                    "Tui",
                    "Terminal UI",
                    new[]
                    {
                        Case("OwnConfigFolder", "Tests keep out of the settings folder of the user", TuiTests.OwnConfigFolder),
                        Case("FallbackWhenNotInteractive", "Non-interactive or small terminal falls back to the CLI", TuiTests.FallbackWhenNotInteractive),
                        Case("WizardSteps", "New evaluation wizard renders every step", TuiTests.WizardSteps),
                        Case("WizardHarnessSandboxStep", "Harness subjects add a confirmed sandbox step", TuiTests.WizardHarnessSandboxStep),
                        Case("DraftMapping", "Wizard answers map to a subject spec and request", TuiTests.DraftMapping),
                        Case("ReportSummary", "Report summary shows bars, badges, strengths and weaknesses", TuiTests.ReportSummary),
                        Case("DimensionDetail", "Dimension detail shows curve, grid and worst cases", TuiTests.DimensionDetail),
                        Case("CaseDetail", "Case detail shows checks, conversation, tool calls and diff", TuiTests.CaseDetail),
                        Case("Compare", "Compare shows deltas and regression markers", TuiTests.Compare),
                        Case("HomeAndSettings", "Home and Settings list reports and saved subjects", TuiTests.HomeAndSettings),
                        Case("LiveRun", "Live run shows progress and failed checks", TuiTests.LiveRun),
                        Case("FocusAuditEveryScreen", "FocusAudit finds no problems on any screen", TuiTests.FocusAuditEveryScreen),
                        Case("Navigation", "Show and Back keep a screen stack", TuiTests.Navigation),
                        Case("Widgets", "Compliance bar, confidence badge and capacity curve", TuiTests.Widgets),
                        new TestCaseDescriptor("Tui", "Screenshots", "Write README screenshots of the main screens", TuiScreenshots.WriteAsync, null, TuiScreenshots.SkipReason)
                    },
                    null,
                    null),
                new TestSuiteDescriptor(
                    "Tui-Evaluate",
                    "Terminal UI runs, live run, multi-model wizard and models",
                    new[]
                    {
                        EvalCase("RunManagerCompletes", "An echo run completes, writes its reports and raises Finished", RunManagerTests.EnqueueCompletes),
                        EvalCase("RunManagerQueues", "Concurrency 1 queues the second run", RunManagerTests.ConcurrencyQueues),
                        EvalCase("RunManagerCancel", "Cancel a queued and a running run", RunManagerTests.CancelQueuedAndRunning),
                        EvalCase("RunManagerSharedSeed", "A batch shares one seed; rerun keeps it", RunManagerTests.BatchSharesSeed),
                        EvalCase("RunManagerFailure", "A subject that throws fails the run or records errors", RunManagerTests.FailurePath),
                        EvalCase("RunsScreenRows", "Runs lists runs; the timer runs only while shown and active", EvaluateScreensTests.RunsScreenRows),
                        EvalCase("RunsScreenKeys", "Runs keys cancel, rerun, remove, open live view and report", EvaluateScreensTests.RunsScreenKeys),
                        EvalCase("LiveRunFollowsHandle", "Live run follows its RunHandle and opens the report", EvaluateScreensTests.LiveRunFollowsHandle),
                        EvalCase("ResumeInTui", "A canceled run keeps its journal and resumes from the Runs screen with the scores of a whole run", RunResumeTests.ResumeInTui),
                        EvalCase("ResumeWithCommand", "A run canceled in the TUI resumes with waffle resume", RunResumeTests.ResumeWithCommand),
                        EvalCase("ProfileSteps", "The performance step runs, packs are left out with a reason and the report shows the sections", RunResumeTests.ProfileSteps),
                        EvalCase("ResumeRefused", "Complete, active and never started runs cannot be resumed", RunResumeTests.ResumeRefused),
                        EvalCase("WizardRunProfile", "The wizard uses a run profile and reports a bad one", RunResumeTests.WizardRunProfile),
                        EvalCase("DraftRunProfile", "A draft with a run profile maps to a request and to run options", RunResumeTests.DraftRunProfile),
                        EvalCase("QuitConfirmed", "Ctrl+C and Ctrl+Q ask, then wait for the partial reports", QuitTests.Confirmed),
                        EvalCase("QuitTwice", "A second Ctrl+C ends at once and the run can be resumed", QuitTests.Twice),
                        EvalCase("QuitSignal", "A signal or a closed terminal still writes partial reports", QuitTests.Signal),
                        EvalCase("JudgeLimits", "The wizard takes the prices of the judge and whether limits count it, and the report has both totals", QuitTests.JudgeLimits),
                        EvalCase("Prices", "The wizard takes prices and refuses a cost cap without one", QuitTests.Prices),
                        EvalCase("Unreadable", "Files that are no report are counted", QuitTests.Unreadable),
                        EvalCase("JournalInUse", "A journal that another process has open is refused before a request", QuitTests.JournalInUse),
                        EvalCase("NoResultsFolder", "A results folder that cannot be written fails before the first request", QuitTests.NoResultsFolder),
                        EvalCase("WizardMultiModel", "Wizard queues one run per model with a shared seed", EvaluateScreensTests.WizardMultiModel),
                        EvalCase("ModelPickers", "Forms list the models of an endpoint and take the chosen one", EvaluateScreensTests.ModelPickers),
                        EvalCase("ModelsScreenActions", "Models checks, discovers, marks, adds and deletes", EvaluateScreensTests.ModelsScreenActions),
                        EvalCase("RenderAndFocus", "Evaluate screens render at 120x40 and 80x24 with clean focus", EvaluateScreensTests.RenderAndFocus)
                    },
                    null,
                    null),
                new TestSuiteDescriptor(
                    "Tui-Results",
                    "Terminal UI results screens",
                    new[]
                    {
                        new TestCaseDescriptor("Tui-Results", "RenderEverySize", "Results screens render at 120x40 and 80x24 with and without reports", ResultsScreensTests.RenderEverySize, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Results", "Dashboard", "Dashboard empty state, full layout and opening a report", ResultsScreensTests.Dashboard, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Results", "Reports", "Reports filter, sort, mark, open, compare, export and delete", ResultsScreensTests.Reports, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Results", "Leaderboard", "Leaderboard ranking, sort by dimension, comparable only and heat map", ResultsScreensTests.Leaderboard, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Results", "LeaderboardFiles", "Leaderboard reads the reports for its ranks, and names one that is gone", ResultsScreensTests.LeaderboardFiles, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Results", "Trends", "Trends model pick, dimension series and opening a report", ResultsScreensTests.Trends, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Results", "ComparePicker", "Compare picker picks, filter, swap and comparison", ResultsScreensTests.ComparePicker, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Results", "FollowIndex", "Results screens follow the report index while shown", ResultsScreensTests.FollowIndex, new[] { "tui" }, null)
                    },
                    null,
                    null),
                new TestSuiteDescriptor(
                    "Tui-Catalog",
                    "Terminal UI catalog and system screens",
                    new[]
                    {
                        new TestCaseDescriptor("Tui-Catalog", "Dimensions", "Dimensions list counts, needs and judge use; Enter opens templates", CatalogScreensTests.Dimensions, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Catalog", "Templates", "Templates tree, case preview with self-test, filter and Esc", CatalogScreensTests.Templates, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Catalog", "TemplatePreviewKinds", "Tool, judged and multi-turn previews; bad variant; same seed same case", CatalogScreensTests.TemplatePreviewKinds, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Catalog", "About", "About shows version, license, folders, counts and keys", CatalogScreensTests.About, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Catalog", "Settings", "Settings save concurrency, theme and results folder", CatalogScreensTests.Settings, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Catalog", "Routes", "Catalog and system routes build their screens", CatalogScreensTests.Routes, new[] { "tui" }, null)
                    },
                    null,
                    null),
                new TestSuiteDescriptor(
                    "Tui-Editor",
                    "Terminal UI template editor",
                    new[]
                    {
                        new TestCaseDescriptor("Tui-Editor", "SuiteFileSplicing", "Replace, add and remove one template; comments and the rest of the file stay", TemplateEditorTests.SuiteFileSplicing, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Editor", "CodeEditorKeys", "Code editor typing, auto-indent, undo, paste, paging and problem lines", TemplateEditorTests.CodeEditorKeys, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Editor", "NewTemplate", "A new template checks valid, saves a suite file waffle validate accepts, and lists as a folder template", TemplateEditorTests.NewTemplate, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Editor", "EditTemplate", "JSON and self-test problems point at lines; save raises the version once and keeps the file", TemplateEditorTests.EditTemplate, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Editor", "CopyAndDelete", "Copy keeps option-driven generators, writes id-keyed ones as literal cases; delete raises the version", TemplateEditorTests.CopyAndDelete, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Editor", "LiteralCasesValidate", "Every built-in template's first case written as a literal template passes waffle validate", TemplateEditorTests.LiteralCasesValidate, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Editor", "UnsavedGuards", "Unsaved changes survive navigation; Esc and Quit ask first", TemplateEditorTests.UnsavedGuards, new[] { "tui" }, null),
                        new TestCaseDescriptor("Tui-Editor", "FirstFolder", "With no suite folder, n asks for one, creates it and saves it in the settings", TemplateEditorTests.FirstFolder, new[] { "tui" }, null)
                    },
                    null,
                    null),
                new TestSuiteDescriptor(
                    "Tui-Shell",
                    "Terminal UI shell",
                    new[]
                    {
                        ShellCase("EveryRouteRenders", "Every route opens and renders with the sidebar at 120x40 and 80x24", ShellTests.EveryRouteRenders),
                        ShellCase("SidebarNavigation", "The sidebar moves with the keyboard and opens routes with Enter and a click", ShellTests.SidebarNavigation),
                        ShellCase("RouteStacks", "Details stack on a route, Esc goes back, Esc at the root goes to the sidebar", ShellTests.RouteStacks),
                        ShellCase("Menus", "F10 menus: switch with Left and Right, run with Enter, close with Esc", ShellTests.Menus),
                        ShellCase("Palette", "Ctrl+K palette filters as you type and runs the choice", ShellTests.Palette),
                        ShellCase("HelpAndKeys", "F1 help lists the keys; g sequences open routes; Ctrl+B toggles the sidebar", ShellTests.HelpAndKeys),
                        ShellCase("ReportIndex", "The report index loads, groups, caches and deletes reports", ShellTests.ReportIndexBehaves)
                    },
                    null,
                    null)
            };
        }

        private static TestCaseDescriptor EvalCase(string id, string name, System.Func<System.Threading.CancellationToken, System.Threading.Tasks.Task> run)
        {
            return new TestCaseDescriptor("Tui-Evaluate", id, name, run, new[] { "tui" }, null);
        }

        private static TestCaseDescriptor ShellCase(string id, string name, System.Func<System.Threading.CancellationToken, System.Threading.Tasks.Task> run)
        {
            return new TestCaseDescriptor("Tui-Shell", id, name, run, new[] { "tui" }, null);
        }

        private static TestCaseDescriptor Case(string id, string name, System.Func<System.Threading.CancellationToken, System.Threading.Tasks.Task> run)
        {
            return new TestCaseDescriptor("Tui", id, name, run, new[] { "tui" }, null);
        }
    }
}

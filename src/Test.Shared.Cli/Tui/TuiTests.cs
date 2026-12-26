namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using TUIKit.Testing;
    using TUIKit.Widgets;
    using Waffle;
    using Waffle.Cli;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;
    using Waffle.Cli.Tui.Widgets;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// TUI test cases: wizard steps, report summary, dimension and case detail, compare, settings, live run, focus
    /// audits on every screen, widgets, and the non-interactive fallback.
    /// </summary>
    public static class TuiTests
    {
        /// <summary>
        /// Tests of the TUI and the commands keep settings, journals and run profiles out of the user's own folder.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task OwnConfigFolder(CancellationToken token)
        {
            string user = Waffle.Cli.Profiles.ConfigPaths.DefaultDirectory();
            using (TuiTestHost host = new TuiTestHost())
                TuiAssert.True(host.Context.Options.Env.ResolveConfigDirectory() != user, "The TUI tests use the folder of the user.");
            string command = user;
            await global::Test.Shared.Cli.CliHarness.RunAsync(new[] { "suites" }, e => command = e.ResolveConfigDirectory(), token).ConfigureAwait(false);
            TuiAssert.True(command != user, "The command tests use the folder of the user.");
        }

        /// <summary>
        /// A redirected or small terminal cannot run the TUI; an interactive one of the minimum size can.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task FallbackWhenNotInteractive(CancellationToken token)
        {
            CliEnvironment redirected = new CliEnvironment { StdoutRedirected = true };
            TuiAssert.True(!WaffleTuiApp.CanRun(redirected), "CanRun must be false when stdout is redirected.");
            TuiAssert.True(!WaffleTuiApp.CanRun(new CliEnvironment { StdinRedirected = true }, 200, 60), "CanRun must be false when stdin is redirected.");
            CliEnvironment interactive = new CliEnvironment { StdinRedirected = false, StdoutRedirected = false };
            TuiAssert.True(!WaffleTuiApp.CanRun(interactive, 40, 10), "CanRun must be false for a 40x10 terminal.");
            TuiAssert.True(WaffleTuiApp.CanRun(interactive, 120, 40), "CanRun must be true for an interactive 120x40 terminal.");
            int code = await WaffleTuiApp.RunAsync(new TuiLaunchOptions { Env = redirected }, token).ConfigureAwait(false);
            TuiAssert.True(code == WaffleTuiApp.FallbackExitCode, "RunAsync must return the fallback code when not interactive, got " + code + ".");
        }

        /// <summary>
        /// Every wizard step renders its fields; Review lists the draft.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task WizardSteps(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                NewEvaluationWizardScreen screen = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Model = "qwen-test", ApiKeyEnv = "OLLAMA_KEY", Endpoint = "http://127.0.0.1:11434/v1" });
                string frame = host.Show(screen);
                TuiAssert.Contains(frame, "Step 1 of", "Subject step");
                TuiAssert.Contains(frame, "Model", "Subject step");
                TuiAssert.Contains(frame, "qwen-test", "Subject step");
                TuiAssert.Contains(frame, "OLLAMA_KEY", "Subject step");

                Dictionary<string, string[]> expected = new Dictionary<string, string[]>
                {
                    { "Connection", new[] { "Check connection" } },
                    { "Dimensions", new[] { "quick", "reasoning", "instructions" } },
                    { "Depth and limits", new[] { "Depth", "Concurrency", "standard" } },
                    { "Judge", new[] { "Use a judge" } },
                    { "Review", new[] { "Model: qwen-test", "Dimensions: quick", "Estimate" } }
                };
                foreach (KeyValuePair<string, string[]> step in expected)
                {
                    TuiAssert.True(screen.Wizard.Next(), "Wizard did not move past " + screen.Wizard.CurrentStep.Title + ": " + screen.Wizard.Error);
                    TuiAssert.True(screen.Wizard.CurrentStep.Title == step.Key, "Expected step " + step.Key + ", got " + screen.Wizard.CurrentStep.Title + ".");
                    string text = host.Render();
                    foreach (string needle in step.Value) TuiAssert.Contains(text, needle, step.Key + " step");
                    TuiAssert.NoEmDash(text, step.Key + " step");
                }
                EvaluationDraft draft = screen.Collect();
                TuiAssert.True(draft.Selection.SequenceEqual(new[] { "quick" }), "The default selection must be the quick preset, got " + String.Join(",", draft.Selection) + ".");
                TuiAssert.True(draft.Model == "qwen-test" && draft.ApiKeyEnv == "OLLAMA_KEY", "Draft lost the prefilled subject.");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// A harness subject adds the sandbox step, which names the sandbox location and must be confirmed.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task WizardHarnessSandboxStep(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                NewEvaluationWizardScreen screen = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Access = "harness", Harness = "codex", Model = "gpt-test" });
                host.Show(screen);
                int guard = 0;
                while (screen.Wizard.CurrentStep.Title != "Sandbox" && guard++ < 10) screen.Wizard.Next();
                TuiAssert.True(screen.Wizard.CurrentStep.Title == "Sandbox", "Harness wizard has no Sandbox step.");
                string text = host.Render();
                TuiAssert.Contains(text, "codex harness will run a real agent", "Sandbox step");
                TuiAssert.Contains(text, "I understand", "Sandbox step");
                TuiAssert.True(!screen.Wizard.Next(), "Sandbox step must not pass without confirmation.");
                TuiAssert.True(screen.Collect().Validate().Any(e => e.Contains("harness sandbox", StringComparison.Ordinal)), "Draft must report the missing confirmation.");

                NewEvaluationWizardScreen api = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Model = "m" });
                TuiAssert.True(!api.Wizard.Steps.First(s => s.Title == "Sandbox").IsApplicable!(), "The Sandbox step must not apply to API subjects.");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// The draft maps depth to case targets and trials, keeps only variable names, and validates.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task DraftMapping(CancellationToken token)
        {
            EvaluationDraft d = new EvaluationDraft { Model = "m", ApiKeyEnv = "MY_KEY", Depth = "thorough", Selection = new List<string> { "full", "-writing" }, Concurrency = 8, MaxCostUsd = 2.5m, PriceOutput = 3m };
            EvaluationRequest r = d.ToRequest();
            TuiAssert.True(r.Variants == null && r.Targets.MinPerDimension == 120 && r.Targets.MinPerSubDimension == 30 && r.Trials == 5, "thorough must map to 120 cases per dimension, 30 per sub-dimension and 5 trials.");
            TuiAssert.True(r.Dimensions.SequenceEqual(new[] { "full", "-writing" }), "Selection must pass through.");
            TuiAssert.True(r.Concurrency == 8 && r.MaxCostUsd == 2.5m, "Limits must pass through.");
            TuiAssert.True(new EvaluationDraft { Depth = "quick" }.Trials == 1, "quick must map to 1 trial.");
            TuiAssert.True(new EvaluationDraft().Targets.MinPerDimension == 60, "standard must map to 60 cases per dimension.");
            TuiAssert.True(new EvaluationDraft { Depth = "quick" }.Targets.MinPerDimension == 40, "quick must map to 40 cases per dimension.");
            SubjectSpec spec = d.ToSubjectSpec();
            TuiAssert.True(spec.ApiKeyEnv == "MY_KEY" && spec.ApiKey == null, "Spec must carry the variable name and no key value.");
            TuiAssert.True(new EvaluationDraft().Validate().Any(), "An empty draft must not validate.");
            TuiAssert.True(!d.Validate().Any(), "A complete draft must validate: " + String.Join("; ", d.Validate()));
            TuiAssert.True(d.ToJudgeSpec() == null, "No judge spec without a judge.");
            return Task.CompletedTask;
        }

        /// <summary>
        /// The report summary shows the dimension table with bars and badges, strengths and weaknesses.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task ReportSummary(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                string text = host.Show(new ReportScreen(host.Shell, TuiSampleData.Report(), null));
                TuiAssert.Contains(text, "Summary", "Report summary");
                TuiAssert.Contains(text, "instructions", "Report summary");
                TuiAssert.Contains(text, "[Medium]", "Report summary");
                TuiAssert.Contains(text, "[High]", "Report summary");
                TuiAssert.Contains(text, "0.72", "Report summary");
                TuiAssert.Contains(text, "█", "Report summary compliance bar");
                TuiAssert.Contains(text, "Weak: instructions.capacity", "Report summary");
                TuiAssert.True(!text.Contains("Weak: Weak:") && !text.Contains("Strong: Strong:"), "Report summary labels must not repeat.");
                TuiAssert.Contains(text, "Provenance", "Report tabs");
                TuiAssert.NoEmDash(text, "Report summary");

                string incomplete = host.Show(new ReportScreen(host.Shell, TuiSampleData.Report(false), null));
                TuiAssert.Contains(incomplete, "INCOMPLETE RUN", "Incomplete report summary");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// A dimension tab shows sub-dimensions, the capacity curve with its knee, and cases worst first; the context
        /// tab shows the needle grid.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task DimensionDetail(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(140, 50))
            {
                EvaluationReport report = TuiSampleData.Report();
                DimensionDetailScreen screen = new DimensionDetailScreen(host.Shell, report, report.Dimensions[0]);
                string text = host.Show(screen);
                TuiAssert.Contains(text, "instructions.capacity", "Dimension detail");
                TuiAssert.Contains(text, "knee at 20 rules", "Dimension detail capacity curve");
                TuiAssert.Contains(text, "rule-14.no-passive-voice", "Dimension detail cases");
                TuiAssert.Contains(text, "27 cases (High needs 30)", "Dimension detail reasons");
                TuiAssert.True(screen.Cases.Count == 1, "Only the dimension's cases are listed.");

                string grid = host.Show(new DimensionDetailScreen(host.Shell, report, report.Dimensions[1]));
                TuiAssert.Contains(grid, "length by depth", "Needle grid");
                TuiAssert.Contains(grid, "16K", "Needle grid");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Case detail shows each check with evidence, the conversation, tool calls and the files diff.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task CaseDetail(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                EvaluationReport report = TuiSampleData.Report();
                CaseDetailScreen screen = new CaseDetailScreen(host.Shell, report, report.Cases[0]);
                string text = host.Show(screen);
                TuiAssert.Contains(text, "rule-14.no-passive-voice", "Case detail checks");
                TuiAssert.Contains(text, "FAILED", "Case detail checks");
                TuiAssert.Contains(text, "was reviewed by", "Case detail evidence");
                TuiAssert.Contains(text, "rules=20", "Case detail parameters");
                TuiAssert.True(screen.Transcript != null, "The transcript must be found by reference.");

                screen.Tabs.Activate(1);
                TuiAssert.Contains(host.Render(), "[user]", "Case detail conversation");
                screen.Tabs.Activate(2);
                TuiAssert.Contains(host.Render(), "write_file", "Case detail tool calls");
                screen.Tabs.Activate(3);
                string diff = host.Render();
                TuiAssert.Contains(diff, "new line", "Case detail diff");
                TuiAssert.NoEmDash(diff, "Case detail");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Compare shows deltas, intervals, significance, regression markers and the result.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task Compare(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                string text = host.Show(new CompareScreen(host.Shell, TuiSampleData.Comparison()));
                TuiAssert.Contains(text, "RESULT: REGRESSION", "Compare");
                TuiAssert.Contains(text, "-0.10", "Compare delta");
                TuiAssert.Contains(text, "REGRESSION", "Compare marker");
                TuiAssert.Contains(text, "instructions.capacity", "Compare sub-dimensions");
                TuiAssert.Contains(text, "Suite instructions differs", "Compare warnings");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Home lists recent reports and saved subjects; Settings saves and lists subjects by variable name only.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task HomeAndSettings(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Profiles.Save("local-qwen", new SubjectSpec { Model = "qwen-test", ApiKeyEnv = "OLLAMA_KEY" });
                DashboardScreen home = new DashboardScreen(host.Shell);
                host.Show(home);
                await host.Shell.Reports.LastLoad.ConfigureAwait(false);
                host.Render();
                host.Shell.Reports.SetItems(new List<ReportSummary> { Waffle.Cli.Tui.ReportSummary.From("r.json", TuiSampleData.Report()) });
                string text = host.Render();
                TuiAssert.Contains(text, "New evaluation", "Dashboard actions");
                TuiAssert.Contains(text, "Compare", "Dashboard actions");
                TuiAssert.Contains(text, "qwen-test", "Dashboard recent reports");
                TuiAssert.Contains(text, "instructions 0.72", "Dashboard weakest dimension");

                SettingsScreen settings = new SettingsScreen(host.Shell);
                string s = host.Show(settings);
                TuiAssert.Contains(s, "Default results folder", "Settings");
                TuiAssert.Contains(s, "env:OLLAMA_KEY", "Settings saved subjects");
                settings.Save();
                TuiAssert.True(host.Context.Settings.ResultsDirectory == "results", "Saving must keep the results folder.");
            }
        }

        /// <summary>
        /// Live run shows progress per dimension, live compliance and failed checks as they arrive.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task LiveRun(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Options.Env.SubjectFactoryOverride = Test.Shared.Cli.CliHarness.Echo(null, null);
                RunHandle run = host.Shell.Runs.Enqueue(new EvaluationDraft { Model = "qwen-test", Depth = "quick", Selection = new List<string> { "output" } });
                LiveRunScreen live = new LiveRunScreen(host.Shell, run);
                host.Show(live);
                await EvaluateTestSupport.WaitAsync(host, () => !run.IsActive, "the run", token).ConfigureAwait(false);
                string text = host.Render();
                TuiAssert.Contains(text, "output", "Live run progress");
                TuiAssert.Contains(text, "Compliance so far", "Live run compliance");
                TuiAssert.Contains(text, run.Progress!.CompletedTrials + "/" + run.Progress.TotalTrials, "Live run trials");
                TuiAssert.Contains(text, " trial ", "Live run failed checks");
                TuiAssert.Contains(text, " in, ", "Live run usage");
                TuiAssert.True(live.FailureCount == run.FailureCount && live.FailureCount > 0, "Failed checks expected.");
            }
        }

        /// <summary>
        /// FocusAudit finds no problems on any screen.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task FocusAuditEveryScreen(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                EvaluationReport report = TuiSampleData.Report();
                List<ITuiScreen> screens = new List<ITuiScreen>
                {
                    new DashboardScreen(host.Shell),
                    new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Model = "m" }),
                    new LiveRunScreen(host.Shell, new RunHandle(1, new EvaluationDraft { Model = "m" })),
                    new ReportScreen(host.Shell, report, null),
                    new DimensionDetailScreen(host.Shell, report, report.Dimensions[0]),
                    new CaseDetailScreen(host.Shell, report, report.Cases[0]),
                    new CompareScreen(host.Shell, TuiSampleData.Comparison()),
                    new SettingsScreen(host.Shell)
                };
                foreach (ITuiScreen screen in screens)
                {
                    host.Shell.Show(screen);
                    host.AssertFocusClean(screen.GetType().Name);
                }
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Navigation: Show pushes, Back pops, the first screen stays.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task Navigation(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Show(new DashboardScreen(host.Shell));
                host.Show(new SettingsScreen(host.Shell));
                TuiAssert.True(host.Shell.Depth == 2, "Two screens expected.");
                TuiAssert.Contains(host.Render(), "Settings", "Header after Show");
                TuiAssert.True(host.Shell.Back(), "Back must pop the settings screen.");
                TuiAssert.True(!host.Shell.Back(), "Back must keep the first screen.");
                TuiAssert.Contains(host.Render(), "Get started", "Dashboard after Back");
            }
            return Task.CompletedTask;
        }

        /// <summary>
        /// Widgets: compliance bar, confidence badge variants, capacity curve text.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task Widgets(CancellationToken token)
        {
            string bar = Snapshot.RenderWidget(new ComplianceBar(0.5, 0.4, 0.6) { BarWidth = 10 }, 40, 1);
            TuiAssert.Contains(bar, "█████░░░░░ 0.50 [0.40, 0.60]", "Compliance bar");
            string empty = Snapshot.RenderWidget(new ComplianceBar(null, null, null) { BarWidth = 4 }, 20, 1);
            TuiAssert.Contains(empty, "░░░░ n/a", "Empty compliance bar");
            TuiAssert.True(ConfidenceBadge.VariantFor(ConfidenceLabelEnum.High) == BadgeVariant.Success, "High is a success badge.");
            TuiAssert.True(ConfidenceBadge.VariantFor(ConfidenceLabelEnum.Insufficient) == BadgeVariant.Error, "Insufficient is an error badge.");
            TuiAssert.Contains(Snapshot.RenderWidget(new ConfidenceBadge(ConfidenceLabelEnum.Medium), 20, 1), "Medium", "Confidence badge");
            CurveResult curve = TuiSampleData.Report().Dimensions[0].SubDimensions[0].Curve!;
            CapacityCurve cc = new CapacityCurve(curve);
            TuiAssert.Contains(cc.TitleText(), "knee at 20 rules", "Capacity curve title");
            string rendered = Snapshot.RenderWidget(cc, 80, 8);
            TuiAssert.Contains(rendered, "40: 0.61 (0/9)", "Capacity curve axis");
            return Task.CompletedTask;
        }
    }
}

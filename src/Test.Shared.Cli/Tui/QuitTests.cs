namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Cli;
    using Waffle.Cli;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;
    using Waffle.Configuration;
    using Waffle.Journaling;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// How the TUI ends while runs are active, the price fields of the wizard, and files that are no report.
    /// </summary>
    public static class QuitTests
    {
        // Runs the real loop of the TUI on a headless terminal, with one run at the gate and one in the queue.
        private static async Task<TuiTestHost> ActiveAsync(GateSubject gated, CancellationToken token)
        {
            TuiTestHost host = new TuiTestHost();
            host.Context.Options.Env.SubjectFactoryOverride = spec => new SubjectBuildResult { Subject = gated };
            host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("m"));
            host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("queued"));
            await EvaluateTestSupport.WaitAsync(host, () => gated.Calls > gated.Free, "the gate", token).ConfigureAwait(false);
            return host;
        }

        private static async Task UntilAsync(Func<bool> condition, string what, CancellationToken token)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (!condition())
            {
                if (sw.Elapsed > TimeSpan.FromSeconds(30)) throw new InvalidOperationException("Timed out waiting for " + what + ".");
                await Task.Delay(10, token).ConfigureAwait(false);
            }
        }

        private static GateSubject Gate()
        {
            return new GateSubject("m", new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)) { Free = 5 };
        }

        private static async Task<string> DescribeAsync(TuiTestHost host)
        {
            StringWriter text = new StringWriter();
            host.Context.Options.Env.Stderr = text;
            await WaffleTuiApp.DescribeAsync(host.Context.Options.Env, host.Shell.Quit.Stopped).ConfigureAwait(false);
            return text.ToString();
        }

        private static async Task PartialAsync(TuiTestHost host, CancellationToken token)
        {
            string[] reports = Directory.GetFiles(host.Context.ResultsDirectory, "*.json");
            TuiAssert.True(reports.Length == 1 && File.Exists(Path.ChangeExtension(reports[0], ".md")), "one partial report, as JSON and Markdown: " + String.Join(", ", reports));
            EvaluationReport report = JsonReportWriter.Deserialize(await File.ReadAllTextAsync(reports[0], token).ConfigureAwait(false));
            TuiAssert.True(!report.Complete && report.Cases.Sum(c => c.Trials.Count(t => t.Status == TrialStatusEnum.Graded)) >= 1, "it is partial and has what was graded");
            string said = await DescribeAsync(host).ConfigureAwait(false);
            TuiAssert.Contains(said, reports[0], "names the report");
            TuiAssert.Contains(said, "waffle resume " , "names the command");
            string journal = said.Substring(said.IndexOf("waffle resume ", StringComparison.Ordinal) + 14).Split('\n')[0].Trim().Trim('\'', '"');
            CliRunResult r = await CliHarness.RunAsync(new string[] { "resume", journal, "--output", Path.Combine(host.Directory, "whole.json"), "--quiet" }, e =>
            {
                e.ConfigDirectory = host.Context.Options.Env.ResolveConfigDirectory();
                e.SubjectFactoryOverride = CliHarness.Echo(null, null);
            }, token).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
        }

        /// <summary>
        /// Ctrl+C and Ctrl+Q ask, and after yes the TUI stays until the partial report is written.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Confirmed(CancellationToken token)
        {
            foreach (string key in new string[] { "ctrl+c", "ctrl+q" })
            {
                using (TuiTestHost host = await ActiveAsync(Gate(), token).ConfigureAwait(false))
                {
                    host.Press(key);
                    await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the question after " + key, token).ConfigureAwait(false);
                    TuiAssert.Contains(host.Render(), "2 runs are active", key);
                    host.Press("escape");
                    await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count == 0 && !host.Shell.Quit.Asking, "the question to close", token).ConfigureAwait(false);
                    TuiAssert.True(host.Shell.Runs.RunningCount == 1 && !host.Shell.Quit.Stopping, "Keep running keeps them");
                    host.Press(key);
                    await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the question again", token).ConfigureAwait(false);
                    Task loop = Task.Run(() => WaffleTuiApp.LoopAsync(host.Shell, token), token);
                    host.Backend.FeedKey("enter");
                    await loop.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                    TuiAssert.True(!host.Shell.Quit.AtOnce && host.Shell.Runs.Runs.All(r => r.State == RunStateEnum.Canceled), "both runs are canceled");
                    await PartialAsync(host, token).ConfigureAwait(false);
                }
            }
        }

        /// <summary>
        /// A second Ctrl+C ends the TUI at once, and the run can be resumed.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Twice(CancellationToken token)
        {
            using (TuiTestHost host = await ActiveAsync(Gate(), token).ConfigureAwait(false))
            {
                host.Press("ctrl+c");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the question", token).ConfigureAwait(false);
                Task loop = Task.Run(() => WaffleTuiApp.LoopAsync(host.Shell, token), token);
                host.Backend.FeedKey("ctrl+c");
                await loop.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                TuiAssert.True(host.Shell.Quit.AtOnce && host.Shell.Runs.RunningCount == 1 && host.Shell.Quit.Stopped.Count == 2, "it did not wait for the run");
                TuiAssert.Contains(await DescribeAsync(host).ConfigureAwait(false), "waffle resume ", "the command");
                host.Shell.Quit.Abandon();
                TuiAssert.True(await host.Shell.Runs.WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false), "the run of the test ends");
            }
        }

        /// <summary>
        /// A signal stops without a question, also when the terminal is gone, and nothing is asked when nothing runs.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Signal(CancellationToken token)
        {
            using (CancellationTokenSource signal = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (TuiTestHost host = await ActiveAsync(Gate(), token).ConfigureAwait(false))
            {
                Task loop = Task.Run(() => WaffleTuiApp.LoopAsync(host.Shell, signal.Token), token);
                await Task.Delay(50, token).ConfigureAwait(false);
                TuiAssert.True(!loop.IsCompleted, "it runs until the signal");
                signal.Cancel();
                await loop.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                await PartialAsync(host, token).ConfigureAwait(false);
            }
            using (TuiTestHost host = await ActiveAsync(Gate(), token).ConfigureAwait(false))
            {
                Task loop = Task.Run(() => WaffleTuiApp.LoopAsync(host.Shell, token), token);
                await UntilAsync(() => host.App.IsRunning, "the loop", token).ConfigureAwait(false);
                // The loop ends although nobody asked it to.
                host.Shell.Post(() => host.App.Quit());
                await loop.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                await PartialAsync(host, token).ConfigureAwait(false);
            }
            foreach (string key in new string[] { "ctrl+c", "ctrl+q" })
            {
                using (TuiTestHost host = new TuiTestHost())
                {
                    host.Render();
                    Task loop = Task.Run(() => WaffleTuiApp.LoopAsync(host.Shell, token), token);
                    host.Backend.FeedKey(key);
                    await loop.WaitAsync(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
                    TuiAssert.True((await DescribeAsync(host).ConfigureAwait(false)).Length == 0, "nothing to say");
                }
            }
        }

        /// <summary>
        /// The wizard takes prices, refuses a cost cap without one in its own step, and the run and its journal use them.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Prices(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                NewEvaluationWizardScreen wizard = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Model = "m" });
                host.Show(wizard);
                for (int i = 0; i < 10 && wizard.Wizard.CurrentStep.Title != "Depth and limits"; i++) TuiAssert.True(wizard.Wizard.Next(), "stuck: " + wizard.Wizard.Error);
                string frame = host.Render();
                TuiAssert.Contains(frame, "Input price", "field");
                TuiAssert.Contains(frame, "Output price", "field");
                for (int i = 0; i < 20 && wizard.Collect().MaxCostUsd == null; i++)
                {
                    host.Press("tab");
                    host.Type("5");
                    // The keys also reach the fields before the cost cap.
                    if (wizard.Collect().MaxCostUsd == null) host.Press("backspace");
                }
                TuiAssert.True(wizard.Collect().MaxCostUsd == 5, "the cost cap was typed");
                TuiAssert.True(!wizard.Wizard.Next() && (wizard.Wizard.Error ?? "").Contains("needs the input price", StringComparison.Ordinal), "refused in this step: " + wizard.Wizard.Error);
                TuiAssert.True(wizard.Wizard.CurrentStep.Title == "Depth and limits", "it stays on the step");
                host.Press("tab");
                host.Type("x");
                TuiAssert.True(!wizard.Wizard.Next() && (wizard.Wizard.Error ?? "").Contains("Enter a price", StringComparison.Ordinal), "a price is a number: " + wizard.Wizard.Error);
                host.Press("backspace");
                host.Type("0.25");
                TuiAssert.True(wizard.Collect().PriceInput == 0.25m && wizard.Wizard.Next(), "goes on with a price: " + wizard.Wizard.Error);
                EvaluationDraft d = wizard.Collect();
                TuiAssert.True(d.ToRequest().Pricing.InputPerMillionTokens == 0.25m && d.ToRequest().MaxCostUsd == 5 && d.Validate().Count == 0, "the request: " + String.Join("; ", d.Validate()));
                TuiAssert.True(d.ToArguments(null).GetDecimal("--price-input") == 0.25m && d.ToArguments(null).GetDecimal("--max-cost-usd") == 5 && d.ToArguments(null).GetDecimal("--price-output") == null, "a resumed run has them too");
                TuiAssert.Contains(String.Join("\n", d.Describe()), "$0.25 input, no output price", "Review");
                d.PriceInput = null;
                TuiAssert.True(d.Validate().Count == 1, "a draft without a price cannot start");
                EvaluationDraft profile = new EvaluationDraft { Model = "m", RunProfileName = "capped", Profile = RunProfileJson.Parse("{\"name\":\"capped\",\"defaults\":{\"limits\":{\"maxCostUsd\":2}}}") };
                TuiAssert.True(profile.Validate().Single().Contains("capped limits the cost", StringComparison.Ordinal), "the cap of a run profile needs prices as well");
                profile.PriceOutput = 1;
                TuiAssert.True(profile.Validate().Count == 0, "and has them now");
                foreach (Action bad in new Action[] { () => d.PriceInput = -1, () => d.PriceOutput = -0.01m, () => d.PriceOutput = 1000000001m }) Test.Shared.Core.CoreAssert.Throws<ArgumentOutOfRangeException>(bad, "range");
                await Task.CompletedTask.ConfigureAwait(false);
            }
        }

        /// <summary>
        /// The judge step takes prices and whether limits count the judge, the estimate has the judge apart, and a report shows the
        /// totals with the judge and without it.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task JudgeLimits(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost(140, 50))
            {
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                NewEvaluationWizardScreen wizard = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Model = "m" });
                host.Show(wizard);
                for (int i = 0; i < 10 && wizard.Wizard.CurrentStep.Title != "Dimensions"; i++) TuiAssert.True(wizard.Wizard.Next(), "stuck: " + wizard.Wizard.Error);
                host.Render();
                // The quick preset has no case for a judge.
                for (int i = 0; i < 10 && !wizard.Collect().Selection.Contains("full"); i++)
                {
                    host.Press("right");
                    if (!wizard.Collect().Selection.Contains("full")) host.Press("tab");
                }
                TuiAssert.True(wizard.Collect().Selection.Contains("full"), "the full preset: " + String.Join(",", wizard.Collect().Selection));
                for (int i = 0; i < 10 && wizard.Wizard.CurrentStep.Title != "Judge"; i++) TuiAssert.True(wizard.Wizard.Next(), "stuck: " + wizard.Wizard.Error);
                string frame = host.Render();
                TuiAssert.Contains(frame, "Input price", "field");
                TuiAssert.Contains(frame, "Leave the judge out of the cost cap and other limits", "checkbox");
                TuiAssert.True(!wizard.Collect().LimitsWithoutJudge && wizard.Collect().JudgePriceInput == null, "the judge counts by default");
                // Which key does what depends on the field that has the focus, so each field is found by what it changes.
                for (int i = 0; i < 30 && !wizard.Collect().JudgeEnabled; i++)
                {
                    host.Press("space");
                    if (!wizard.Collect().JudgeEnabled) host.Press("tab");
                }
                Type(host, wizard, "j", d => d.JudgeModel == "j");
                Type(host, wizard, "2", d => d.JudgePriceInput == 2);
                Type(host, wizard, "3", d => d.JudgePriceOutput == 3);
                for (int i = 0; i < 30 && !wizard.Collect().LimitsWithoutJudge; i++)
                {
                    host.Press("tab");
                    if (wizard.Collect().JudgeEnabled) host.Press("space");
                    if (!wizard.Collect().JudgeEnabled) host.Press("space");
                }
                EvaluationDraft draft = wizard.Collect();
                TuiAssert.True(draft.JudgeEnabled && draft.LimitsWithoutJudge && draft.JudgePriceInput == 2 && draft.JudgePriceOutput == 3 && draft.ToRequest().LimitsIncludeJudge == false, "the judge step: " + String.Join("; ", draft.Describe()));
                for (int i = 0; i < 5 && wizard.Wizard.CurrentStep.Title != "Review"; i++) TuiAssert.True(wizard.Wizard.Next(), "stuck: " + wizard.Wizard.Error);
                for (int i = 0; i < 400 && !host.Render().Contains("of the judge", StringComparison.Ordinal); i++) await Task.Delay(25, token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "tokens of the judge", "the estimate");

                EvaluationReport report = ResultsSampleData.Report("priced", 3, 0.5, 0.5, 1, true);
                report.Usage = new UsageSummary { InputTokens = 1000, OutputTokens = 200, Requests = 7, EstimatedCostUsd = 2, JudgeRequests = 3, JudgeInputTokens = 30, JudgeOutputTokens = 4, JudgeCostUsd = 0.5m };
                TuiAssert.Contains(Usage(host, report), "$2.5", "cost with the judge");
                report.Usage.JudgeCostUsd = null;
                string text = Usage(host, report);
                TuiAssert.Contains(text, "not known", "a judge without prices");
                TuiAssert.Contains(text, "$2", "the cost of the model stays");
                foreach (string row in new string[] { "Requests with judge", "Tokens with judge", "Tokens without judge", "Cost with judge" }) TuiAssert.Contains(text, row, "row");
                report.Usage.JudgeRequests = 0;
                report.Usage.JudgeInputTokens = null;
                report.Usage.JudgeOutputTokens = null;
                TuiAssert.True(!Usage(host, report).Contains("with judge", StringComparison.Ordinal), "without a judge there is one total");
            }
        }

        // Moves on until typing into the field with the focus has the wanted effect.
        private static void Type(TuiTestHost host, NewEvaluationWizardScreen wizard, string text, Func<EvaluationDraft, bool> done)
        {
            for (int i = 0; i < 30 && !done(wizard.Collect()); i++)
            {
                host.Press("tab");
                host.Type(text);
                if (!done(wizard.Collect())) host.Press("backspace");
            }
            TuiAssert.True(done(wizard.Collect()), "no field took '" + text + "': " + String.Join("; ", wizard.Collect().Describe()));
        }

        private static string Usage(TuiTestHost host, EvaluationReport report)
        {
            ReportScreen screen = new ReportScreen(host.Shell, report, null);
            host.Show(screen);
            screen.Tabs.Activate(1 + report.Dimensions.Count + (report.Performance == null ? 0 : 1) + (report.Packs == null ? 0 : 1));
            return host.Render();
        }

        /// <summary>
        /// Files of the results folder that are no report are counted and named on Reports and on the dashboard.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task Unreadable(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                string dir = host.Context.ResultsDirectory;
                Directory.CreateDirectory(dir);
                await File.WriteAllTextAsync(Path.Combine(dir, "broken.json"), "{bad", token).ConfigureAwait(false);
                await File.WriteAllTextAsync(Path.Combine(dir, "a.compare.json"), "{}", token).ConfigureAwait(false);
                await File.WriteAllTextAsync(Path.Combine(dir, "notes.txt"), "x", token).ConfigureAwait(false);
                await RefreshAsync(host, token).ConfigureAwait(false);
                host.Shell.Navigate("dashboard");
                TuiAssert.Contains(host.Render(), "1 file cannot be read as a report (broken.json)", "Dashboard without reports");
                await File.WriteAllTextAsync(Path.Combine(dir, "good.json"), JsonReportWriter.Serialize(ReportSamples.Make("m", new List<double> { 1 })), token).ConfigureAwait(false);
                await File.WriteAllTextAsync(Path.Combine(dir, "empty.json"), "", token).ConfigureAwait(false);
                await RefreshAsync(host, token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "2 files cannot be read", "Dashboard");
                host.Shell.Navigate("reports");
                string frame = host.Render();
                TuiAssert.Contains(frame, "1 of 1", "Reports");
                TuiAssert.Contains(frame, "2 files cannot be read as reports", "Reports");
                foreach (string file in new string[] { "broken.json", "empty.json" }) File.Delete(Path.Combine(dir, file));
                await RefreshAsync(host, token).ConfigureAwait(false);
                TuiAssert.True(host.Shell.Reports.UnreadableNote() == null && !host.Render().Contains("cannot be read", StringComparison.Ordinal), "no note when every file is fine");
            }
        }

        /// <summary>
        /// The journal of a run that another process has resumed is refused before a request, and names that process.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task JournalInUse(CancellationToken token)
        {
            using (TuiTestHost host = await ActiveAsync(Gate(), token).ConfigureAwait(false))
            {
                RunHandle run = host.Shell.Runs.Runs.Single(r => r.State == RunStateEnum.Running);
                host.Shell.Runs.CancelAll();
                await EvaluateTestSupport.WaitAsync(host, () => host.Shell.Runs.Runs.All(r => !r.IsActive), "the cancel", token).ConfigureAwait(false);
                EchoSubject s = new EchoSubject("m");
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(s, null);
                RunHandle? again;
                using (FileRunJournal other = JournalFiles.Create(run.JournalPath!))
                {
                    await other.OpenAsync(token).ConfigureAwait(false);
                    again = host.Shell.Runs.Resume(run);
                    TuiAssert.True(again != null, "it can be asked for");
                    await EvaluateTestSupport.WaitAsync(host, () => !again!.IsActive, "the refusal", token).ConfigureAwait(false);
                    TuiAssert.True(again!.State == RunStateEnum.Failed && s.Calls == 0 && (again.Error ?? "").Contains("in use by process " + Environment.ProcessId, StringComparison.Ordinal), again.State + " after " + s.Calls + " requests: " + again.Error);
                }
                RunHandle? free = host.Shell.Runs.Resume(again!);
                await EvaluateTestSupport.WaitAsync(host, () => !free!.IsActive, "the resumed run", token).ConfigureAwait(false);
                TuiAssert.True(free!.State == RunStateEnum.Completed, "it runs when the journal is free: " + free.Error);
            }
        }

        /// <summary>
        /// A results folder that cannot be written fails a run before its first request.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task NoResultsFolder(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                EchoSubject s = new EchoSubject("m");
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(s, null);
                await File.WriteAllTextAsync(host.Context.ResultsDirectory, "a file", token).ConfigureAwait(false);
                RunHandle run = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("m"));
                await EvaluateTestSupport.WaitAsync(host, () => !run.IsActive, "the run", token).ConfigureAwait(false);
                TuiAssert.True(run.State == RunStateEnum.Failed && s.Calls == 0 && (run.Error ?? "").Contains("results folder", StringComparison.Ordinal), run.State + " after " + s.Calls + " requests: " + run.Error);
            }
        }

        private static async Task RefreshAsync(TuiTestHost host, CancellationToken token)
        {
            await host.Shell.Reports.RefreshAsync().ConfigureAwait(false);
            await EvaluateTestSupport.WaitAsync(host, () => !host.Shell.Reports.Loading, "the reports", token).ConfigureAwait(false);
        }
    }
}

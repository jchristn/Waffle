namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Cli;
    using Waffle;
    using Waffle.Cli;
    using Waffle.Cli.Arguments;
    using Waffle.Cli.Commands;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;
    using Waffle.Configuration;
    using Waffle.Packs;
    using Waffle.Reporting;
    using Waffle.Subjects;

    /// <summary>
    /// Run profiles, journals and resume in the TUI.
    /// </summary>
    public static class RunResumeTests
    {
        private const string _Small = "{\"name\":\"small\",\"description\":\"two cases each\",\"selection\":[\"output.json\"],\"defaults\":{\"trials\":2},\"steps\":{\"behavior\":{\"variants\":2,\"concurrency\":1}}}";

        private static EvaluationDraft Small(string model, int seed)
        {
            return new EvaluationDraft { Model = model, Seed = seed, RunProfileName = "small", Profile = RunProfileJson.Parse(_Small) };
        }

        private static async Task<RunHandle> CanceledAsync(TuiTestHost host, int free, CancellationToken token)
        {
            GateSubject gated = new GateSubject("m", new TaskCompletionSource<bool>()) { Free = free };
            host.Context.Options.Env.SubjectFactoryOverride = spec => new SubjectBuildResult { Subject = gated };
            RunHandle run = host.Shell.Runs.Enqueue(Small("m", 5));
            await EvaluateTestSupport.WaitAsync(host, () => gated.Calls > free, "the gate", token).ConfigureAwait(false);
            host.Shell.Runs.Cancel(run);
            await EvaluateTestSupport.WaitAsync(host, () => !run.IsActive, "the cancel", token).ConfigureAwait(false);
            TuiAssert.True(run.State == RunStateEnum.Canceled && run.JournalPath != null && File.Exists(run.JournalPath), "A canceled run must keep its journal, got " + run.State + " " + run.Error);
            return run;
        }

        private static string Scores(EvaluationReport report)
        {
            return report.Complete + " " + report.ConfigurationHash + " " + report.Overall.Score + " " + String.Join(",", report.Cases.Select(c => c.CaseId + "=" + c.Score));
        }

        /// <summary>
        /// Cancel, then resume with u on the Runs screen.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ResumeInTui(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                RunHandle whole = host.Shell.Runs.Enqueue(Small("m", 5));
                await EvaluateTestSupport.WaitAsync(host, () => !whole.IsActive, "the whole run", token).ConfigureAwait(false);
                TuiAssert.True(whole.State == RunStateEnum.Completed && whole.JournalPath == null, "A complete run keeps no journal: " + whole.Error);
                host.Shell.Runs.ClearFinished();

                RunHandle stopped = await CanceledAsync(host, 3, token).ConfigureAwait(false);
                string journal = stopped.JournalPath!;
                EchoSubject rest = new EchoSubject("m");
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(rest, null);
                host.Shell.Navigate("runs");
                TuiAssert.Contains(host.Render(), "u resume", "Runs screen");
                host.Press("u");
                TuiAssert.True(host.Shell.Runs.Runs.Count == 2, "Resume must add a run.");
                RunHandle next = host.Shell.Runs.Runs[1];
                await EvaluateTestSupport.WaitAsync(host, () => !next.IsActive, "the resumed run", token).ConfigureAwait(false);
                TuiAssert.True(next.State == RunStateEnum.Completed && next.ResumeFrom == journal, "Expected Completed, got " + next.State + ": " + next.Error);
                TuiAssert.True(Scores(next.Report!) == Scores(whole.Report!), "The resumed run must equal the whole run.");
                TuiAssert.True(rest.Calls == whole.Report!.Usage.Requests - 3, "Finished trials must not repeat: " + rest.Calls);
                TuiAssert.True(!File.Exists(journal) && next.JournalPath == null, "The journal must be gone.");
                TuiAssert.True(host.Shell.Runs.Resume(stopped) == null, "A run resumes once.");
            }
        }

        /// <summary>
        /// The command continues a journal the TUI wrote.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ResumeWithCommand(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                CliEnvironment env = host.Context.Options.Env;
                string own = RunProfileFiles.Folder(env);
                Directory.CreateDirectory(own);
                await File.WriteAllTextAsync(Path.Combine(own, "small.json"), _Small, token).ConfigureAwait(false);
                RunHandle stopped = await CanceledAsync(host, 2, token).ConfigureAwait(false);
                CliRunResult r = await CliHarness.RunAsync(new[] { "resume", stopped.JournalPath! }, e =>
                {
                    e.ConfigDirectory = env.ResolveConfigDirectory();
                    e.SubjectFactoryOverride = CliHarness.Echo(null, null);
                }, token).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                TuiAssert.True(Directory.GetFiles(host.Context.ResultsDirectory, "*.json").Any(f => JsonReportWriter.Deserialize(File.ReadAllText(f)).Complete), "The report goes to the results folder of the TUI.");
            }
        }

        /// <summary>
        /// The steps of a run profile: performance runs, packs are left out with a reason, and the report shows the section.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ProfileSteps(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                EvaluationDraft draft = Small("m", 5);
                draft.Profile = RunProfileJson.Parse(_Small.Replace("\"steps\":{", "\"steps\":{\"performance\":{\"warmupIterations\":0,\"repetitions\":1,\"inputTokens\":[100],\"outputTokens\":16},\"packs\":{\"trials\":1},", StringComparison.Ordinal));
                string review = String.Join("\n", draft.Describe());
                TuiAssert.Contains(review, "Performance step: runs after the cases", "Review");
                TuiAssert.Contains(review, "Packs step: does not run in the TUI", "Review");
                TuiAssert.True(!String.Join("\n", Small("m", 5).Describe()).Contains(" step: ", StringComparison.Ordinal), "A profile without the steps says nothing about them.");
                RunHandle run = host.Shell.Runs.Enqueue(draft);
                await EvaluateTestSupport.WaitAsync(host, () => !run.IsActive, "the run", token).ConfigureAwait(false);
                EvaluationReport report = run.Report!;
                TuiAssert.True(run.State == RunStateEnum.Completed && run.JournalPath == null && report.Performance != null && report.Packs == null, "Expected a performance section: " + run.Error);
                TuiAssert.True(report.Warnings.Any(w => w.Contains("The packs step did not run: the TUI runs no packs", StringComparison.Ordinal)), "The reason: " + String.Join("; ", report.Warnings));

                report.Packs = new PackEvaluation { Complete = false, StopReason = "a limit" };
                ReportScreen screen = new ReportScreen(host.Shell, report, null);
                string text = host.Show(screen);
                TuiAssert.Contains(text, "Performance", "Tabs");
                TuiAssert.Contains(text, "Packs", "Tabs");
                host.AssertFocusClean("ReportScreen with steps");
                bool performance = false;
                bool packs = false;
                for (int i = 0; i < 10; i++)
                {
                    host.Press("right");
                    text = host.Render();
                    performance |= text.Contains("latency/100", StringComparison.Ordinal);
                    packs |= text.Contains("Incomplete: a limit.", StringComparison.Ordinal);
                }
                TuiAssert.True(performance && packs, "Both tabs must show their results: " + performance + " " + packs);
            }
        }

        /// <summary>
        /// Runs without anything to resume.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ResumeRefused(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                host.Context.Options.Env.SubjectFactoryOverride = EvaluateTestSupport.Gated(gate);
                RunHandle active = host.Shell.Runs.Enqueue(Small("a", 1));
                RunHandle queued = host.Shell.Runs.Enqueue(Small("b", 1));
                TuiAssert.True(host.Shell.Runs.Resume(active) == null, "An active run cannot be resumed.");
                host.Shell.Runs.Cancel(queued);
                TuiAssert.True(host.Shell.Runs.Resume(queued) == null, "A run that never started has no journal.");
                gate.SetResult(true);
                await EvaluateTestSupport.WaitAsync(host, () => !active.IsActive, "the run", token).ConfigureAwait(false);
                TuiAssert.True(active.State == RunStateEnum.Completed && host.Shell.Runs.Resume(active) == null && host.Shell.Runs.Runs.Count == 2, "A complete run cannot be resumed.");
            }
        }

        /// <summary>
        /// The run profile field of the wizard.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task WizardRunProfile(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                string own = RunProfileFiles.Folder(host.Context.Options.Env);
                Directory.CreateDirectory(own);
                await File.WriteAllTextAsync(Path.Combine(own, "small.json"), _Small, token).ConfigureAwait(false);
                NewEvaluationWizardScreen screen = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Model = "m" });
                host.Show(screen);
                int guard = 0;
                while (screen.Wizard.CurrentStep.Title != "Depth and limits" && guard++ < 10) screen.Wizard.Next();
                TuiAssert.Contains(host.Render(), "Run profile", "The limits step");
                screen.RunProfileField.Value = "nope";
                TuiAssert.True(!screen.Wizard.Next(), "An unknown run profile must stop the wizard.");
                TuiAssert.True(screen.Collect().Validate().Any(e => e.Contains("nope", StringComparison.Ordinal)), "The draft must name the bad profile.");
                screen.RunProfileField.Value = " small ";
                while (screen.Wizard.CurrentStep.Title != "Review" && guard++ < 20) TuiAssert.True(screen.Wizard.Next(), "Stuck: " + screen.Wizard.Error);
                await EvaluateTestSupport.WaitAsync(host, () => host.Render().Contains(" trials, about", StringComparison.Ordinal), "the estimate", token).ConfigureAwait(false);
                string review = host.Render();
                TuiAssert.Contains(review, "Run profile: small (two cases each)", "Review");
                TuiAssert.Contains(review, "output.json (from the run profile)", "Review");
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                screen.Start();
                RunHandle run = host.Shell.Runs.Runs.Single();
                await EvaluateTestSupport.WaitAsync(host, () => !run.IsActive, "the run", token).ConfigureAwait(false);
                TuiAssert.True(run.State == RunStateEnum.Completed && run.Report!.Cases.All(c => c.SubDimension == "output.json" && c.Trials.Count == 2), "The run must follow the profile: " + run.Error);
            }
        }

        /// <summary>
        /// Mapping of a draft.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task DraftRunProfile(CancellationToken token)
        {
            EvaluationDraft d = Small("m", 5);
            try
            {
                d.RunProfileName = null!;
                throw new InvalidOperationException("A null run profile name must be refused.");
            }
            catch (ArgumentNullException)
            {
                TuiAssert.True(d.RunProfileName == "small", "The name stays.");
            }
            TuiAssert.True(!RunProfileJson.HasValues(WithoutSeed(d.ToRequest())) && !d.ToRequest().DimensionsGiven, "The profile alone decides.");
            TuiAssert.True(!d.ToArguments(null).Has("--depth") && !d.ToArguments(null).Has("--dimensions") && d.ToArguments(null).GetString("--run-profile") == "small", "Arguments with a profile.");
            d.Selection = new List<string> { "code", "-code.sql" };
            TuiAssert.True(d.ToRequest().DimensionsGiven && d.ToArguments(null).GetString("--dimensions") == "code,-code.sql", "A selection made in the wizard wins.");

            EvaluationDraft plain = new EvaluationDraft
            {
                Model = "m", Provider = "anthropic", Endpoint = "http://127.0.0.1:1", ApiKeyEnv = "K", Depth = "quick", Concurrency = 7, Label = "l", JudgeEnabled = true, JudgeModel = "j", JudgeApiKeyEnv = "JK", JudgePriceInput = 2, JudgePriceOutput = 3.5m, LimitsWithoutJudge = true, MaxCostUsd = 4, PriceInput = 1,
                Selection = new List<string> { "output" }, SuiteDirectories = new List<string> { "/s" }
            };
            ParsedArguments a = plain.ToArguments("/r");
            SubjectSpec spec = RunOptionsMapper.ToSubjectSpec(a, null, n => null);
            TuiAssert.True(spec.Provider == "anthropic" && spec.Endpoint == plain.Endpoint && spec.ApiKeyEnv == "K" && RunOptionsMapper.ToJudgeSpec(a, n => null)!.ApiKeyEnv == "JK", "Subject and judge.");
            string wanted = System.Text.Json.JsonSerializer.Serialize(Describe(plain.ToRequest()));
            string got = System.Text.Json.JsonSerializer.Serialize(Describe(RunOptionsMapper.ToRequest(a, null)));
            TuiAssert.True(wanted == got, "The options must give the same settings: " + wanted + " and " + got);
            TuiAssert.True(plain.ToRequest().LimitsIncludeJudge == false && RunOptionsMapper.ToRequest(a, null).LimitsIncludeJudge == false && new EvaluationDraft { Model = "m" }.ToRequest().LimitsIncludeJudge == null, "The judge is left out of the limits.");
            TuiAssert.True(a.GetDecimal("--judge-price-input") == 2 && a.GetDecimal("--judge-price-output") == 3.5m && plain.ToJudgeOptions().Pricing.OutputPerMillionTokens == 3.5m && plain.ToJudgeOptions().SubjectModel == "m", "Prices of the judge.");
            string review = String.Join("\n", plain.Describe());
            TuiAssert.True(review.Contains("Cost cap: $4", StringComparison.Ordinal) && review.Contains("without the judge", StringComparison.Ordinal) && review.Contains("Judge prices per 1M tokens", StringComparison.Ordinal), "Review: " + review);
            plain.LimitsWithoutJudge = false;
            plain.JudgePriceInput = null;
            plain.JudgePriceOutput = null;
            review = String.Join("\n", plain.Describe());
            TuiAssert.True(review.Contains("the judge included", StringComparison.Ordinal) && review.Contains("without prices of the judge the cost cap cannot count it", StringComparison.Ordinal), "Review without prices: " + review);
            foreach (Action bad in new Action[] { () => plain.JudgePriceInput = -1, () => plain.JudgePriceOutput = 1000000001m })
            {
                bool refused = false;
                try
                {
                    bad();
                }
                catch (ArgumentOutOfRangeException)
                {
                    refused = true;
                }
                TuiAssert.True(refused && plain.JudgePriceInput == null && plain.JudgePriceOutput == null, "A price outside its range must be refused.");
            }
            TuiAssert.True(a.GetString("--results-dir") == "/r" && a.GetStrings("--suite-dir").Single() == "/s" && a.GetString("--label") == "l", "Folders and label.");
            return Task.CompletedTask;
        }

        private static RunSettings WithoutSeed(EvaluationRequest request)
        {
            RunSettings s = request.ExplicitSettings(RunStepEnum.Behavior);
            s.Seed = null;
            return s;
        }

        private static List<string> Describe(EvaluationRequest request)
        {
            RunSettings s = request.ExplicitSettings(RunStepEnum.Behavior);
            return RunSettingCatalog.All.Where(d => d.Get(s) != null).Select(d => d.Name + "=" + d.Get(s)).ToList();
        }
    }
}

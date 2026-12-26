namespace Test.Shared.Tui
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Cli;
    using Test.Shared.Stub;
    using Waffle.Cli.Tui;
    using Waffle.Cli.Tui.Screens;
    using Waffle.Cli.Tui.Services;
    using Waffle.Subjects;

    /// <summary>
    /// The Evaluate area: Runs, Live run, the multi-model wizard and Models.
    /// </summary>
    public static class EvaluateScreensTests
    {
        /// <summary>
        /// Runs lists runs with their state; the refresh timer runs only while the screen is shown and runs are active.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task RunsScreenRows(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                host.Shell.Navigate("runs");
                RunsScreen screen = (RunsScreen)host.Shell.Current!;
                string empty = host.Render();
                TuiAssert.Contains(empty, "No runs yet", "Runs empty state");
                TuiAssert.Contains(empty, "press n for a new evaluation", "Runs empty state");
                TuiAssert.True(!screen.TimerActive, "No timer without active runs.");

                TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                host.Context.Options.Env.SubjectFactoryOverride = EvaluateTestSupport.Gated(gate);
                host.Shell.Runs.EnqueueBatch(new[] { EvaluateTestSupport.Draft("gate-a"), EvaluateTestSupport.Draft("gate-b") });
                string text = host.Render();
                TuiAssert.Contains(text, "gate-a", "Runs rows");
                TuiAssert.Contains(text, "gate-b", "Runs rows");
                TuiAssert.Contains(text, "Queued", "Runs rows");
                TuiAssert.Contains(text, "1 running, 1 queued", "Runs summary");
                TuiAssert.NoEmDash(text, "Runs");
                TuiAssert.True(screen.TimerActive, "The refresh timer must run while runs are active.");

                host.Shell.Navigate("dashboard");
                await EvaluateTestSupport.WaitAsync(host, () => !screen.TimerActive, "the timer to stop after leaving", token).ConfigureAwait(false);
                gate.SetResult(true);
                await EvaluateTestSupport.WaitAsync(host, () => host.Shell.Runs.Runs.All(r => !r.IsActive), "the runs", token).ConfigureAwait(false);
                host.Shell.Navigate("runs");
                text = host.Render();
                TuiAssert.Contains(text, "Completed", "Runs after completion");
                TuiAssert.True(!((RunsScreen)host.Shell.Current!).TimerActive, "No timer once every run has finished.");
            }
        }

        /// <summary>
        /// Runs keys: x cancels (confirming a running run), r reruns, Delete removes, Enter opens the live view, o the report.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task RunsScreenKeys(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                host.Context.Options.Env.SubjectFactoryOverride = EvaluateTestSupport.Gated(gate);
                RunHandle a = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-a"));
                RunHandle b = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-b"));
                host.Shell.Navigate("runs");
                RunsScreen screen = (RunsScreen)host.Shell.Current!;
                host.Render();

                screen.Table.Select(1);
                host.Press("x");
                TuiAssert.True(b.State == RunStateEnum.Canceled, "x must cancel a queued run at once, got " + b.State + ".");

                screen.Table.Select(0);
                string confirm = host.Press("x");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the confirmation", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "Cancel run", "Cancel confirmation");
                host.Press("enter");
                await EvaluateTestSupport.WaitAsync(host, () => !a.IsActive, "the canceled run", token).ConfigureAwait(false);
                TuiAssert.True(a.State == RunStateEnum.Canceled, "Confirmed x must cancel the running run, got " + a.State + ".");

                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                screen.Table.Select(0);
                host.Press("r");
                TuiAssert.True(host.Shell.Runs.Runs.Count == 3, "r must queue a rerun.");
                RunHandle rerun = host.Shell.Runs.Runs[2];
                await EvaluateTestSupport.WaitAsync(host, () => !rerun.IsActive, "the rerun", token).ConfigureAwait(false);

                screen.Table.Select(1);
                host.Press("delete");
                TuiAssert.True(!host.Shell.Runs.Runs.Contains(b), "Delete must remove a finished run.");

                int index = host.Shell.Runs.Runs.ToList().IndexOf(rerun);
                screen.Table.Select(index);
                host.Press("enter");
                TuiAssert.True(host.Shell.Current is LiveRunScreen live && ReferenceEquals(live.Run, rerun), "Enter must open the live view of the selected run.");
                host.Press("escape");
                TuiAssert.True(ReferenceEquals(host.Shell.Current, screen), "Esc must go back to Runs.");
                screen.Table.Select(index);
                host.Press("o");
                TuiAssert.True(host.Shell.Current is ReportScreen && host.Shell.CurrentRouteId == "reports", "o must open the report in Reports.");
                gate.TrySetResult(true);
            }
        }

        /// <summary>
        /// The live view follows its run: queued, running, then finished with Enter opening the report. Esc leaves
        /// the run going.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task LiveRunFollowsHandle(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            {
                TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                host.Context.Options.Env.SubjectFactoryOverride = EvaluateTestSupport.Gated(gate);
                RunHandle a = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-a"));
                RunHandle b = host.Shell.Runs.Enqueue(EvaluateTestSupport.Draft("gate-b"));
                host.Shell.Navigate("runs");
                LiveRunScreen queued = new LiveRunScreen(host.Shell, b);
                TuiAssert.Contains(host.Show(queued), "Queued: waiting", "Queued live view");
                host.Press("escape");
                TuiAssert.True(b.State == RunStateEnum.Queued, "Leaving the live view must not touch the run.");

                LiveRunScreen live = new LiveRunScreen(host.Shell, a);
                host.Show(live);
                await EvaluateTestSupport.WaitAsync(host, () => a.Progress != null && a.Progress.TotalTrials > 0, "progress", token).ConfigureAwait(false);
                string running = host.Render();
                TuiAssert.Contains(running, "output", "Live progress");
                TuiAssert.Contains(running, "trials", "Live status");
                host.Press("escape");
                TuiAssert.True(a.State == RunStateEnum.Running, "Esc must not cancel the run.");

                host.Show(live);
                gate.SetResult(true);
                await EvaluateTestSupport.WaitAsync(host, () => !a.IsActive, "the run", token).ConfigureAwait(false);
                string done = host.Render();
                TuiAssert.Contains(done, "Finished: Enter opens the report", "Finished live view");
                TuiAssert.True(live.FailureCount == a.FailureCount && live.FailureCount > 0, "The timeline must show every failure.");
                TuiAssert.True(live.TimelineTexts().Any(t => t.Contains("trial", StringComparison.Ordinal)), "Failed checks must be listed.");
                TuiAssert.NoEmDash(done, "Live run");
                host.Press("enter");
                TuiAssert.True(host.Shell.Current is ReportScreen, "Enter must open the report when finished.");
                await EvaluateTestSupport.WaitAsync(host, () => !b.IsActive, "the second run", token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// The model editor and the judge step list the models of an endpoint, and the chosen one goes into the form. Ollama
        /// works with an address without a path.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ModelPickers(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            using (StubModelServer server = new StubModelServer(null))
            {
                server.Models = new List<string> { "found-a", "found-b" };
                string root = server.OpenAiEndpoint.GetLeftPart(UriPartial.Authority);
                ModelEditScreen editor = new ModelEditScreen(host.Shell, null, new SubjectSpec { Provider = "ollama", Endpoint = root });
                host.Shell.Show(editor);
                TuiAssert.Contains(host.Render(), "List models", "Editor");
                TuiAssert.True(editor.ToSpec().Provider == "ollama", "The editor must keep the provider.");
                Task pick = editor.PickModelAsync(token);
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the list", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "found-b", "List");
                host.Press("down");
                host.Press("enter");
                await EvaluateTestSupport.WaitAsync(host, () => editor.ToSpec().Model == "found-b", "the chosen model", token).ConfigureAwait(false);
                await pick.ConfigureAwait(false);

                pick = editor.PickModelAsync(token);
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the second list", token).ConfigureAwait(false);
                host.Press("escape");
                await EvaluateTestSupport.WaitAsync(host, () => pick.IsCompleted, "the closed list", token).ConfigureAwait(false);
                TuiAssert.True(editor.ToSpec().Model == "found-b", "Leaving the list must keep the name.");

                server.Models = new List<string>();
                await editor.PickModelAsync(token).ConfigureAwait(false);
                await EvaluateTestSupport.WaitAsync(host, () => host.Render().Contains("lists no models", StringComparison.Ordinal), "the message about an empty list", token).ConfigureAwait(false);
                TuiAssert.True(host.App.Modals.Count == 0, "An empty list opens nothing.");
                server.Models = new List<string> { "judge-a" };

                NewEvaluationWizardScreen wizard = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Provider = "ollama", Endpoint = root, Model = "m" });
                host.Shell.Show(wizard);
                TuiAssert.True(wizard.CollectAll()[0].Provider == "ollama", "The wizard must keep the provider.");
                wizard.SetJudgeEndpoint("ollama", root);
                pick = wizard.PickJudgeModelAsync(token);
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the judge's list", token).ConfigureAwait(false);
                host.Press("enter");
                await EvaluateTestSupport.WaitAsync(host, () => wizard.CollectAll()[0].JudgeModel == "judge-a", "the chosen judge", token).ConfigureAwait(false);
                SubjectSpec judge = wizard.CollectAll()[0].ToJudgeSpec()!;
                TuiAssert.True(judge.Provider == "ollama" && judge.Model == "judge-a", "Choosing a judge must turn it on.");
            }
        }

        /// <summary>
        /// The wizard runs several models: saved, typed and discovered at the endpoint; Review shows the plan per model
        /// and Start queues one run each with a shared seed, then opens Runs.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task WizardMultiModel(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            using (StubModelServer server = new StubModelServer(null))
            {
                server.Models = new List<string> { "found-a", "found-b" };
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                host.Context.Profiles.Save("local", new SubjectSpec { Model = "saved-m", Endpoint = server.OpenAiEndpoint.ToString(), ApiKeyEnv = "LOCAL_KEY" });
                host.Shell.Navigate("new");
                TuiAssert.True(host.Shell.Current is NewEvaluationWizardScreen, "The new route must open the wizard.");
                NewEvaluationWizardScreen wizard = new NewEvaluationWizardScreen(host.Shell, new SubjectSpec { Endpoint = server.OpenAiEndpoint.ToString() });
                host.Shell.Replace(wizard);
                string first = host.Render();
                TuiAssert.Contains(first, "saved-m", "Saved models listed");
                TuiAssert.True(wizard.Choices.Any(c => c.Source == "saved" && c.Name == "local"), "Saved subjects must be offered.");

                wizard.ModelTable.Select(0);
                host.Shell.FocusBody();
                wizard.ModelTable.SetMarked(0, true);
                TuiAssert.True(wizard.MarkedChoices().Count == 1, "Marking must select the saved model.");

                await wizard.DiscoverAsync(token).ConfigureAwait(false);
                await EvaluateTestSupport.WaitAsync(host, () => wizard.Choices.Any(c => c.Spec.Model == "found-b"), "discovered models", token).ConfigureAwait(false);
                TuiAssert.Contains(wizard.ModelStatus, "Found 2 models", "Discovery status");
                TuiAssert.True(server.Requests.Any(r => r.Path == "/v1/models"), "Discovery must call GET /v1/models.");
                int found = wizard.Choices.ToList().FindIndex(c => c.Spec.Model == "found-a");
                wizard.ModelTable.SetMarked(found, true);
                wizard.AddChoice(new ModelChoice { Spec = new SubjectSpec { Model = "typed-m" }, Source = "typed" }, true);

                List<EvaluationDraft> drafts = wizard.CollectAll();
                TuiAssert.True(drafts.Select(d => d.Model).SequenceEqual(new[] { "saved-m", "found-a", "typed-m" }), "One draft per marked model, got " + String.Join(",", drafts.Select(d => d.Model)) + ".");
                TuiAssert.True(drafts[0].ApiKeyEnv == "LOCAL_KEY", "A saved model keeps its key variable.");
                List<string> review = NewEvaluationWizardScreen.ReviewLines(drafts);
                TuiAssert.True(review.Any(l => l.Contains("share one seed", StringComparison.Ordinal)), "Review must say the runs share a seed.");
                TuiAssert.True(review.Any(l => l.Contains("3. Model: typed-m", StringComparison.Ordinal)), "Review must list each model.");

                int guard = 0;
                while (wizard.Wizard.CurrentStep.Title != "Review" && guard++ < 10) TuiAssert.True(wizard.Wizard.Next(), "Wizard stuck at " + wizard.Wizard.CurrentStep.Title + ": " + wizard.Wizard.Error);
                string reviewFrame = host.Render();
                TuiAssert.Contains(reviewFrame, "3 models, one run each", "Review step");
                TuiAssert.NoEmDash(reviewFrame, "Review step");

                wizard.Start();
                host.Render();
                TuiAssert.True(host.Shell.CurrentRouteId == "runs" && host.Shell.Current is RunsScreen, "Start must open Runs.");
                TuiAssert.True(host.Shell.Runs.Runs.Count == 3, "Start must queue three runs.");
                TuiAssert.True(host.Shell.Runs.Runs.Select(r => r.Draft.Seed).Distinct().Count() == 1, "The runs must share one seed.");
                await EvaluateTestSupport.WaitAsync(host, () => host.Shell.Runs.Runs.All(r => !r.IsActive), "the runs", token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Models lists saved and discovered models, checks a connection, marks models for evaluation, adds, edits
        /// and deletes.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static async Task ModelsScreenActions(CancellationToken token)
        {
            using (TuiTestHost host = new TuiTestHost())
            using (StubModelServer server = new StubModelServer(null))
            {
                server.Models = new List<string> { "found-a" };
                host.Context.Options.Env.SubjectFactoryOverride = CliHarness.Echo(null, null);
                host.Shell.Reports.SetItems(new[] { ReportSummary.From("/tmp/sample.json", TuiSampleData.Report()) });
                host.Context.Profiles.Save("local", new SubjectSpec { Model = "qwen-test", Endpoint = "http://127.0.0.1:11434/v1", ApiKeyEnv = "OLLAMA_KEY" });
                host.Shell.Navigate("models");
                ModelsScreen screen = (ModelsScreen)host.Shell.Current!;
                string text = host.Render();
                TuiAssert.Contains(text, "local", "Saved model");
                TuiAssert.Contains(text, "qwen-test", "Saved model");
                TuiAssert.Contains(text, "not checked", "Connection column");
                TuiAssert.True(!text.Contains("never", StringComparison.Ordinal), "qwen-test has a report, so it was evaluated.");

                screen.Table.Select(0);
                host.Press("c");
                await EvaluateTestSupport.WaitAsync(host, () => host.Render().Contains("ok ", StringComparison.Ordinal), "the connection check", token).ConfigureAwait(false);
                TuiAssert.Contains(screen.DetailText, "served model qwen-test", "Check detail");

                int listed = await screen.DiscoverAsync(new SubjectSpec { Provider = "openai", Endpoint = server.OpenAiEndpoint.ToString() }, token).ConfigureAwait(false);
                TuiAssert.True(listed == 1, "Discovery must list one model.");
                await EvaluateTestSupport.WaitAsync(host, () => screen.Table.Rows.Any(r => r.Spec.Model == "found-a"), "the discovered model", token).ConfigureAwait(false);
                TuiAssert.Contains(host.Render(), "found-a", "Discovered row");

                screen.Table.Select(0);
                host.Press("space");
                screen.Table.Select(1);
                host.Press("space");
                TuiAssert.True(screen.Targets().Count == 2, "Space must mark both models.");
                host.Press("e");
                TuiAssert.True(host.Shell.Current is NewEvaluationWizardScreen, "e must open the wizard.");
                NewEvaluationWizardScreen wizard = (NewEvaluationWizardScreen)host.Shell.Current!;
                TuiAssert.True(wizard.MarkedChoices().Select(c => c.Spec.Model).SequenceEqual(new[] { "qwen-test", "found-a" }), "The wizard must start with the marked models, got " + String.Join(",", wizard.MarkedChoices().Select(c => c.Spec.Model)) + ".");

                host.Shell.Navigate("models");
                screen = (ModelsScreen)host.Shell.Current!;
                host.Render();
                TuiAssert.True(screen.Table.Rows.Any(r => r.Spec.Model == "found-a"), "Discovered models must survive leaving the screen.");
                screen.Table.Select(screen.Table.Rows.ToList().FindIndex(r => r.Spec.Model == "found-a"));
                host.Press("delete");
                TuiAssert.True(!screen.Table.Rows.Any(r => r.Spec.Model == "found-a"), "Delete must forget a discovered model.");

                host.Press("a");
                TuiAssert.True(host.Shell.Current is ModelEditScreen, "a must open the editor.");
                ModelEditScreen editor = (ModelEditScreen)host.Shell.Current!;
                TuiAssert.True(!editor.Save(), "An empty form must not save.");
                host.Type("remote");
                host.Press("tab");
                host.Press("tab");
                host.Press("tab");
                host.Type("http://127.0.0.1:9/v1");
                host.Press("tab");
                host.Type("new-model");
                host.Press("tab");
                host.Type("NEW_KEY");
                host.Press("ctrl+s");
                TuiAssert.True(host.Shell.Current is ModelsScreen, "Saving must go back, current " + host.Shell.Current!.Title + ".");
                SubjectSpec? saved = host.Context.Profiles.Get("remote");
                TuiAssert.True(saved != null && saved.Model == "new-model" && saved.ApiKeyEnv == "NEW_KEY" && saved.ApiKey == null, "The editor must store the subject with the variable name only.");

                screen = (ModelsScreen)host.Shell.Current!;
                TuiAssert.Contains(host.Render(), "new-model", "Added model listed");
                screen.Table.Select(screen.Table.Rows.ToList().FindIndex(r => r.Name == "remote"));
                host.Press("delete");
                await EvaluateTestSupport.WaitAsync(host, () => host.App.Modals.Count > 0, "the delete confirmation", token).ConfigureAwait(false);
                host.Press("enter");
                await EvaluateTestSupport.WaitAsync(host, () => host.Context.Profiles.Get("remote") == null, "the delete", token).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Every Evaluate screen renders at 120 by 40 and 80 by 24 without em dashes, with a clean focus audit.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        public static Task RenderAndFocus(CancellationToken token)
        {
            foreach (int[] size in new[] { new[] { 120, 40 }, new[] { 80, 24 } })
            {
                using (TuiTestHost host = new TuiTestHost(size[0], size[1], false))
                {
                    host.Context.Profiles.Save("local", new SubjectSpec { Model = "qwen-test" });
                    RunHandle run = new RunHandle(1, EvaluateTestSupport.Draft("m"));
                    List<ITuiScreen> screens = new List<ITuiScreen>
                    {
                        new RunsScreen(host.Shell),
                        new LiveRunScreen(host.Shell, run),
                        new ModelsScreen(host.Shell),
                        new ModelEditScreen(host.Shell, "local", host.Context.Profiles.Get("local")),
                        NewEvaluationWizardScreen.ForModels(host.Shell, new[] { new SubjectSpec { Model = "a" }, new SubjectSpec { Model = "b" } })
                    };
                    foreach (ITuiScreen screen in screens)
                    {
                        string where = screen.GetType().Name + " at " + size[0] + "x" + size[1];
                        string text = host.Show(screen);
                        TuiAssert.NoEmDash(text, where);
                        TuiAssert.True(text.Contains(TuiText.Plain(screen.Title).Split(' ')[0], StringComparison.Ordinal) || text.Contains("Runs", StringComparison.Ordinal), where + " must show its title.");
                        host.AssertFocusClean(where);
                        if (screen is IScreenKeys keys) TuiAssert.True(keys.ScreenKeys().Count > 0, where + " must list its keys.");
                    }
                }
            }
            return Task.CompletedTask;
        }
    }
}

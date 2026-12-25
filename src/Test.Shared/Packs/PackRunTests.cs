namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Touchstone.Core;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Hosting;
    using Waffle.Packs;
    using Waffle.Subjects;
    using Waffle.Workspaces;

    /// <summary>
    /// Running packs: trials, settings, timeouts, retries, limits, cancellation and pass rates. The packs use graders
    /// without commands where possible, so this suite needs no tools.
    /// </summary>
    public static class PackRunTests
    {
        private const string _Suite = "PackRuns";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Running task packs", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "PassRate", "Pass rate is the mean over tasks, with an interval over tasks", PassRateAsync),
                new TestCaseDescriptor(_Suite, "Changes", "Results list the agent's changes; each trial starts clean and is deleted", ChangesAsync),
                new TestCaseDescriptor(_Suite, "Settings", "Trials and other settings follow the scopes, and results say where they came from", SettingsAsync),
                new TestCaseDescriptor(_Suite, "Scopes", "Settings for an unknown task are an error; for an absent pack a warning", ScopesAsync),
                new TestCaseDescriptor(_Suite, "Filter", "Only selected and enabled tasks run", FilterAsync),
                new TestCaseDescriptor(_Suite, "TimeoutFails", "Running out of time is a failed trial by default", TimeoutFailsAsync),
                new TestCaseDescriptor(_Suite, "TimeoutError", "With onTrialTimeout error it is couldNotRun", TimeoutErrorAsync),
                new TestCaseDescriptor(_Suite, "TimeoutOrder", "Profile, then manifest, then default decide the time limit", TimeoutOrderAsync),
                new TestCaseDescriptor(_Suite, "AttemptTimeout", "An attempt timeout and a subject's own timeout end the trial", AttemptTimeoutAsync),
                new TestCaseDescriptor(_Suite, "Retries", "Transient errors are retried in a new workspace; others are not", RetriesAsync),
                new TestCaseDescriptor(_Suite, "RetryWaitTimeout", "Waiting to retry counts toward the trial's time", RetryWaitAsync),
                new TestCaseDescriptor(_Suite, "Requests", "The request limit stops further trials and marks the run incomplete", RequestsAsync),
                new TestCaseDescriptor(_Suite, "Tokens", "Token and cost limits stop further trials", TokensAsync),
                new TestCaseDescriptor(_Suite, "StepTimeout", "The step's time limit ends the run with what is done", StepTimeoutAsync),
                new TestCaseDescriptor(_Suite, "Cancel", "Cancellation throws and leaves no workspace", CancelAsync),
                new TestCaseDescriptor(_Suite, "Concurrency", "Step, pack and task concurrency hold at the same time", ConcurrencyAsync),
                new TestCaseDescriptor(_Suite, "MissingTool", "A missing tool is couldNotRun and the agent is not started", MissingToolAsync),
                new TestCaseDescriptor(_Suite, "NoWorkspace", "A workspace that cannot be created is couldNotRun", NoWorkspaceAsync),
                new TestCaseDescriptor(_Suite, "NotGraded", "Trials without a verdict stay out of the pass rate", NotGradedAsync),
                new TestCaseDescriptor(_Suite, "UnexpectedError", "A bug in a subject surfaces and leaves no workspace", UnexpectedAsync),
                new TestCaseDescriptor(_Suite, "Json", "Results are written as camelCase JSON", JsonAsync),
                new TestCaseDescriptor(_Suite, "Finished", "Finished trials are taken over, count toward limits and are not run again", FinishedAsync),
                new TestCaseDescriptor(_Suite, "LimiterWait", "Waiting for the shared limiter does not count toward a trial's time and takes one place", LimiterWaitAsync),
                new TestCaseDescriptor(_Suite, "Observer", "The process observer hears about commands in a workspace", ObserverAsync),
                new TestCaseDescriptor(_Suite, "BadRequests", "Duplicate, invalid and unknown packs and tasks are refused", BadRequestsAsync)
            });
        }

        /// <summary>
        /// A pack whose tasks pass when value.txt says new.
        /// </summary>
        private static PackBuilder Tasks(params string[] ids)
        {
            PackBuilder b = new PackBuilder().Add("want/value.txt", "new\n");
            foreach (string id in ids) b.Task(id, "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}");
            return b;
        }

        private static PackEvaluationRequest Request(RunSettings? settings, params TaskPack[] packs)
        {
            RunSettings s = settings ?? new RunSettings();
            s.Trials ??= 1;
            s.RetryBaseDelayMs ??= 1;
            return new PackEvaluationRequest { Packs = packs.ToList(), Settings = s };
        }

        private static async Task FinishedAsync(CancellationToken ct)
        {
            TaskPack pack = Tasks("a", "b").Load();
            List<TaskResult> seen = new List<TaskResult>();
            FakeAgent first = new FakeAgent(async (r, n, t) =>
            {
                if (n % 2 == 0) await SolveAsync(r).ConfigureAwait(false);
                return "";
            }) { Usage = new TokenUsage { InputTokens = 100, OutputTokens = 10 } };
            PackEvaluationRequest request = Request(new RunSettings { Trials = 2, Concurrency = 1 }, pack);
            PackEvaluation whole = await new TaskPackEvaluator().EvaluatePacksAsync(request, first, ct).ConfigureAwait(false);
            seen.AddRange(whole.Packs[0].Tasks.SelectMany(t => t.Trials));
            CoreAssert.Equal(4, seen.Count, "four trials");

            FakeAgent second = new FakeAgent((r, n, t) => Task.FromResult("")) { Usage = new TokenUsage { InputTokens = 100, OutputTokens = 10 } };
            request.Finished = seen.Where(r => r.Task == "a").Append(new TaskResult { Pack = pack.Id, Task = "gone", Trial = 0 }).Append(new TaskResult { Pack = pack.Id, Task = "a", Trial = 40 }).ToList();
            List<TaskResult> reported = new List<TaskResult>();
            request.Progress = new ListProgress(reported);
            PackEvaluation resumed = await new TaskPackEvaluator().EvaluatePacksAsync(request, second, ct).ConfigureAwait(false);
            CoreAssert.Equal(2, second.Calls, "only b runs");
            CoreAssert.Equal("b,b", String.Join(",", reported.Select(r => r.Task)), "only new trials are reported");
            CoreAssert.Equal("4 True 440 4", resumed.PlannedTrials + " " + resumed.Complete + " " + (resumed.InputTokens + resumed.OutputTokens) + " " + resumed.Requests, "totals");
            CoreAssert.True(ReferenceEquals(resumed.Packs[0].Tasks[0].Trials[0], seen.First(r => r.Task == "a")), "the old result is used");

            request.Settings!.Limits = new RunLimits { MaxTokens = 200 };
            FakeAgent none = new FakeAgent((r, n, t) => Task.FromResult(""));
            PackEvaluation spent = await new TaskPackEvaluator().EvaluatePacksAsync(request, none, ct).ConfigureAwait(false);
            CoreAssert.Equal("0 False", none.Calls + " " + spent.Complete, "tokens from before count toward the limit");
            CoreAssert.Throws<ArgumentNullException>(() => request.Finished = null!, "null");
            CoreAssert.Throws<ArgumentException>(() => request.Finished = new List<TaskResult> { null! }, "a null item");
        }

        private static async Task LimiterWaitAsync(CancellationToken ct)
        {
            TaskPack pack = Tasks("a").Load();
            HostConcurrencyLimiter limiter = new HostConcurrencyLimiter(1, 1);
            IDisposable held = await limiter.AcquireAsync(new ConcurrencyRequest { Host = "x" }, ct).ConfigureAwait(false);
            FakeAgent agent = new FakeAgent(async (r, n, t) =>
            {
                await SolveAsync(r).ConfigureAwait(false);
                return "";
            });
            PackEvaluationRequest request = Request(new RunSettings { TrialTimeoutSeconds = 1 }, pack);
            request.Limiter = limiter;
            Task<PackEvaluation> run = new TaskPackEvaluator().EvaluatePacksAsync(request, agent, ct);
            await Task.Delay(1500, ct).ConfigureAwait(false);
            CoreAssert.Equal(0, agent.Calls, "the subject waits for a place");
            held.Dispose();
            PackEvaluation result = await run.ConfigureAwait(false);
            CoreAssert.Equal(1, result.Packs[0].Passed, "passed after the wait");
            using (await limiter.AcquireAsync(new ConcurrencyRequest { Host = "x" }, ct).WaitAsync(TimeSpan.FromSeconds(5), ct).ConfigureAwait(false))
            {
                // The place was given back.
            }
        }

        private static async Task ObserverAsync(CancellationToken ct)
        {
            CountingObserver observer = new CountingObserver();
            IProcessObserver? before = ProcessRunner.Observer;
            ProcessRunner.Observer = observer;
            try
            {
                IWorkspace workspace = await new LocalWorkspaceProvider().CreateAsync("observer", ct).ConfigureAwait(false);
                await using (workspace.ConfigureAwait(false))
                {
                    WorkspaceCommandResult done = await workspace.RunAsync(new WorkspaceCommand("dotnet", new string[] { "--version" }), ct).ConfigureAwait(false);
                    CoreAssert.True(done.Started && done.ExitCode == 0, done.StandardError);
                    CoreAssert.Equal("1 1", observer.StartedCount + " " + observer.EndedCount, "started and ended");
                    await workspace.RunAsync(new WorkspaceCommand("no-such-program-here", null), ct).ConfigureAwait(false);
                    CoreAssert.Equal("1 1", observer.StartedCount + " " + observer.EndedCount, "a command that never started");
                }
            }
            finally
            {
                ProcessRunner.Observer = before;
            }
        }

        private static Task SolveAsync(EpisodeRequest request)
        {
            return PackAssert.WriteAsync(request.Workspace!, "value.txt", "new\n");
        }

        private static FakeAgent Solver()
        {
            return new FakeAgent(async (r, _, _) =>
            {
                await SolveAsync(r).ConfigureAwait(false);
                return "done";
            });
        }

        private static Task<PackEvaluation> RunAsync(PackEvaluationRequest request, IEpisodeSubject agent, CancellationToken token)
        {
            return new TaskPackEvaluator().EvaluatePacksAsync(request, agent, token);
        }

        private static async Task PassRateAsync(CancellationToken token)
        {
            int[] solved = new int[1];
            FakeAgent agent = new FakeAgent(async (r, _, _) =>
            {
                // Task a always passes, b one time in four, c never.
                if (r.Prompt == "Do a." || (r.Prompt == "Do b." && Interlocked.Increment(ref solved[0]) == 1)) await SolveAsync(r).ConfigureAwait(false);
                return "done";
            });
            PackEvaluation e = await RunAsync(Request(new RunSettings { Trials = 4 }, Tasks("a", "b", "c").Valid()), agent, token).ConfigureAwait(false);
            PackResult p = e.Packs.Single();
            CoreAssert.True(e.Complete && e.StopReason == null, "complete");
            CoreAssert.Equal("12,12,5,7,0,0", e.PlannedTrials + "," + e.Requests + "," + p.Passed + "," + p.Failed + "," + p.CouldNotRun + "," + p.NotGraded, "counts");
            CoreAssert.Equal("1,0.25,0", String.Join(",", p.Tasks.Select(t => t.PassRate!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture))), "task rates");
            CoreAssert.True(Math.Abs(p.PassRate!.Value - 1.25 / 3) < 1e-9, "mean over tasks");
            CoreAssert.Equal(3, p.GradedTasks, "tasks in the interval");
            // Wilson score interval for 1.25 of 3 with z = 1.96: 0.46347 plus or minus 0.37238.
            CoreAssert.True(Math.Abs(p.IntervalLow!.Value - 0.0911) < 0.0005 && Math.Abs(p.IntervalHigh!.Value - 0.8358) < 0.0005, "interval " + p.IntervalLow + " to " + p.IntervalHigh);
            CoreAssert.Equal("0,1,2,3", String.Join(",", p.Tasks[1].Trials.Select(t => t.Trial)), "trials in order");
        }

        private static async Task ChangesAsync(CancellationToken token)
        {
            IWorkspace root = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (root.ConfigureAwait(false))
            {
                FakeAgent agent = new FakeAgent(async (r, _, _) =>
                {
                    CoreAssert.Equal(r.Workspace!.LocalPath, r.SandboxDirectory, "both ways to name the folder");
                    CoreAssert.Equal("old\n", await PackAssert.ReadAsync(r.Workspace!, "value.txt").ConfigureAwait(false), "each trial starts clean");
                    CoreAssert.True(await PackAssert.ReadAsync(r.Workspace!, "extra.txt").ConfigureAwait(false) == null, "nothing of another trial");
                    CoreAssert.Equal(1, (await r.Workspace!.SnapshotAsync(token).ConfigureAwait(false)).Files.Count, "the agent does not see the expected files");
                    await SolveAsync(r).ConfigureAwait(false);
                    await PackAssert.WriteAsync(r.Workspace!, "extra.txt", "x").ConfigureAwait(false);
                    return "message";
                });
                PackEvaluationRequest request = Request(new RunSettings { Trials = 5 }, Tasks("a").Valid());
                request.Workspaces = new LocalWorkspaceProvider { RootDirectory = root.LocalPath };
                List<TaskResult> seen = new List<TaskResult>();
                request.Progress = new ListProgress(seen);
                PackEvaluation e = await RunAsync(request, agent, token).ConfigureAwait(false);
                foreach (TaskResult t in e.Packs[0].Tasks[0].Trials)
                {
                    PackAssert.Outcome(TaskOutcomeEnum.Passed, t);
                    CoreAssert.Equal("extra.txt:Added,value.txt:Modified", String.Join(",", t.Changes.Select(c => c.Path + ":" + c.Kind)), "changes");
                    CoreAssert.Equal("message", t.Output, "output");
                    CoreAssert.True(t.TokensEstimated && t.OutputTokens > 0, "tokens are estimated without usage");
                }
                CoreAssert.Equal(5, seen.Count, "progress");
                CoreAssert.Equal(0, Directory.GetFileSystemEntries(root.LocalPath!).Length, "workspaces are deleted");
            }
        }

        private static async Task SettingsAsync(CancellationToken token)
        {
            RunProfile profile = new RunProfile();
            StepProfile step = new StepProfile { Settings = new RunSettings { Trials = 2 } };
            step.For(SettingScopeEnum.Pack, "small").Trials = 3;
            step.For(SettingScopeEnum.Task, "small/b").Trials = 1;
            profile.Steps[RunStepEnum.Packs] = step;
            PackEvaluationRequest request = new PackEvaluationRequest { Packs = new List<TaskPack> { Tasks("a", "b").Valid(), new PackBuilder { Id = "other" }.Add("want/value.txt", "new\n").Task("c", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}").Valid() }, Profile = profile };
            PackEvaluation e = await RunAsync(request, Solver(), token).ConfigureAwait(false);
            CoreAssert.Equal("3,1,2", String.Join(",", e.Packs.SelectMany(p => p.Tasks).Select(t => t.Trials.Count)), "pack, task and step scope");
            PackAssert.Contains(e.Packs[0].Tasks[0].Settings["trials"], "3 (", "value and origin");
            CoreAssert.True(e.Packs[0].Tasks[0].Settings["trials"] != "3 (default)", "not the default");
            PackAssert.Contains(e.Packs[0].Tasks[0].Settings["onTrialTimeout"], "fail", "a timeout fails in packs");
            CoreAssert.Equal("3600 (default)", e.Packs[0].Tasks[0].Settings["trialTimeoutSeconds"], "time limit");
            request.Settings = new RunSettings { Trials = 4 };
            PackEvaluation given = await RunAsync(request, Solver(), token).ConfigureAwait(false);
            CoreAssert.Equal("3,1,4", String.Join(",", given.Packs.SelectMany(p => p.Tasks).Select(t => t.Trials.Count)), "the request replaces the step's value and leaves narrower ones");
        }

        private static async Task ScopesAsync(CancellationToken token)
        {
            RunProfile profile = new RunProfile();
            StepProfile step = new StepProfile();
            profile.Steps[RunStepEnum.Packs] = step;
            step.For(SettingScopeEnum.Task, "absent/x").Trials = 1;
            step.For(SettingScopeEnum.Pack, "missing").Trials = 1;
            PackEvaluationRequest request = Request(null, Tasks("a").Valid());
            request.Profile = profile;
            PackEvaluation e = await RunAsync(request, Solver(), token).ConfigureAwait(false);
            CoreAssert.Equal(2, e.Warnings.Count, String.Join("; ", e.Warnings));
            step.For(SettingScopeEnum.Task, "small/typo").Trials = 1;
            WaffleConfigurationException ex = await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => RunAsync(request, Solver(), token), "typo").ConfigureAwait(false);
            PackAssert.Contains(ex.Message, "small/typo", "names it");
        }

        private static async Task FilterAsync(CancellationToken token)
        {
            RunProfile profile = new RunProfile();
            StepProfile step = new StepProfile();
            step.For(SettingScopeEnum.Task, "small/b").Enabled = false;
            profile.Steps[RunStepEnum.Packs] = step;
            PackEvaluationRequest request = Request(null, Tasks("a", "b", "c").Valid());
            request.Profile = profile;
            CoreAssert.Equal("a,c", String.Join(",", (await RunAsync(request, Solver(), token).ConfigureAwait(false)).Packs[0].Tasks.Select(t => t.Task)), "enabled");
            request.Tasks.Add("small/c");
            CoreAssert.Equal("c", String.Join(",", (await RunAsync(request, Solver(), token).ConfigureAwait(false)).Packs[0].Tasks.Select(t => t.Task)), "selected");
            request.Tasks[0] = "small/b";
            PackEvaluation none = await RunAsync(request, Solver(), token).ConfigureAwait(false);
            CoreAssert.True(none.Packs.Count == 0 && none.Warnings.Count == 1, "nothing to run is a warning");
        }

        private static FakeAgent Hanging()
        {
            return new FakeAgent(async (_, _, t) =>
            {
                await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                return "";
            });
        }

        private static async Task<TaskResult> OneAsync(RunSettings settings, IEpisodeSubject agent, CancellationToken token)
        {
            PackEvaluation e = await RunAsync(Request(settings, Tasks("a").Valid()), agent, token).ConfigureAwait(false);
            CoreAssert.True(e.Complete, "complete");
            return e.Packs[0].Tasks[0].Trials.Single();
        }

        private static async Task TimeoutFailsAsync(CancellationToken token)
        {
            TaskResult r = await OneAsync(new RunSettings { TrialTimeoutSeconds = 1 }, Hanging(), token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
            CoreAssert.True(r.TimedOut && !r.SubjectError && r.Score == 0, "marked, with score 0");
            CoreAssert.Equal(1, r.Attempts, "a timeout is not retried");
        }

        private static async Task TimeoutErrorAsync(CancellationToken token)
        {
            TaskResult r = await OneAsync(new RunSettings { TrialTimeoutSeconds = 1, OnTrialTimeout = "error" }, Hanging(), token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
            CoreAssert.True(r.TimedOut && r.Score == null, "marked, without a score");
        }

        private static async Task TimeoutOrderAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("want/value.txt", "new\n").Task("a", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}", ",'timeoutSeconds':1").Valid();
            PackEvaluation e = await RunAsync(Request(null, pack), Hanging(), token).ConfigureAwait(false);
            CoreAssert.True(e.Packs[0].Tasks[0].Trials[0].TimedOut, "the manifest's limit");
            CoreAssert.Equal("1 (pack manifest)", e.Packs[0].Tasks[0].Settings["trialTimeoutSeconds"], "origin");
            e = await RunAsync(Request(new RunSettings { TrialTimeoutSeconds = 600 }, pack), Solver(), token).ConfigureAwait(false);
            PackAssert.Contains(e.Packs[0].Tasks[0].Settings["trialTimeoutSeconds"], "600 (", "the profile's limit wins");
            PackEvaluationRequest request = Request(null, Tasks("a").Valid());
            request.DefaultTimeoutSeconds = 1;
            CoreAssert.True((await RunAsync(request, Hanging(), token).ConfigureAwait(false)).Packs[0].Tasks[0].Trials[0].TimedOut, "the default limit");
        }

        private static async Task AttemptTimeoutAsync(CancellationToken token)
        {
            TaskResult r = await OneAsync(new RunSettings { AttemptTimeoutSeconds = 1, TrialTimeoutSeconds = 600 }, Hanging(), token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
            PackAssert.Contains(r.Reason, "within 1 seconds", "which limit");
            FakeAgent own = new FakeAgent((_, _, _) => throw new SubjectException("harness timed out", null, true) { Failure = SubjectFailureEnum.Timeout });
            r = await OneAsync(new RunSettings(), own, token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
            CoreAssert.True(r.TimedOut && own.Calls == 1, "the subject's own timeout counts the same");
        }

        private static async Task RetriesAsync(CancellationToken token)
        {
            FakeAgent flaky = new FakeAgent(async (r, call, _) =>
            {
                CoreAssert.Equal("old\n", await PackAssert.ReadAsync(r.Workspace!, "value.txt").ConfigureAwait(false), "a new workspace for each attempt");
                await SolveAsync(r).ConfigureAwait(false);
                if (call < 3) throw new SubjectException("busy", null, true);
                return "done";
            });
            TaskResult ok = await OneAsync(new RunSettings { MaxRetries = 2 }, flaky, token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Passed, ok);
            CoreAssert.Equal(3, ok.Attempts, "attempts");
            FakeAgent busy = new FakeAgent((_, _, _) => throw new SubjectException("busy", null, true));
            TaskResult r = await OneAsync(new RunSettings { MaxRetries = 2 }, busy, token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
            CoreAssert.True(r.SubjectError && busy.Calls == 3 && r.Reason == "busy", "gave up after two retries");
            FakeAgent broken = new FakeAgent((_, _, _) => throw new SubjectException("no key", null, false));
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, await OneAsync(new RunSettings { MaxRetries = 2 }, broken, token).ConfigureAwait(false));
            CoreAssert.Equal(1, broken.Calls, "a lasting error is not retried");
        }

        private static async Task RetryWaitAsync(CancellationToken token)
        {
            FakeAgent busy = new FakeAgent((_, _, _) => throw new SubjectException("busy", null, true));
            TaskResult r = await OneAsync(new RunSettings { TrialTimeoutSeconds = 1, MaxRetries = 5, RetryBaseDelayMs = 50000 }, busy, token).ConfigureAwait(false);
            CoreAssert.True(r.TimedOut && r.Outcome == TaskOutcomeEnum.Failed && busy.Calls == 1, "timed out while waiting");
        }

        private static async Task RequestsAsync(CancellationToken token)
        {
            FakeAgent agent = Solver();
            PackEvaluation e = await RunAsync(Request(new RunSettings { Trials = 5, Concurrency = 3, Limits = new RunLimits { MaxRequests = 4 } }, Tasks("a", "b").Valid()), agent, token).ConfigureAwait(false);
            CoreAssert.Equal("4,4,10", agent.Calls + "," + e.Requests + "," + e.PlannedTrials, "stopped at the limit");
            CoreAssert.True(!e.Complete, "incomplete");
            PackAssert.Contains(e.StopReason, "4 requests", "reason");
            CoreAssert.Equal(4, e.Packs[0].Passed, "results so far are kept");
        }

        private static async Task TokensAsync(CancellationToken token)
        {
            FakeAgent agent = Solver();
            // Each trial uses 1,000 and reserves 600 of input, as the one before used, and 1,024 of output.
            agent.Usage = new TokenUsage { InputTokens = 600, OutputTokens = 400 };
            PackEvaluation e = await RunAsync(Request(new RunSettings { Trials = 10, Concurrency = 1, Limits = new RunLimits { MaxTokens = 3700 } }, Tasks("a").Valid()), agent, token).ConfigureAwait(false);
            CoreAssert.Equal("3,1800,1200", agent.Calls + "," + e.InputTokens + "," + e.OutputTokens, "a trial that could cross the limit is not started");
            CoreAssert.True(!e.Complete, "incomplete");
            CoreAssert.True(!e.Packs[0].Tasks[0].Trials[0].TokensEstimated, "reported usage");
            PackEvaluation free = await RunAsync(Request(new RunSettings { Limits = new RunLimits { MaxCostUsd = 0.01m } }, Tasks("a").Valid()), agent, token).ConfigureAwait(false);
            PackAssert.Contains(String.Join(";", free.Warnings), "maxCostUsd", "a cost limit without prices is a warning");
        }

        private static async Task StepTimeoutAsync(CancellationToken token)
        {
            FakeAgent agent = new FakeAgent(async (r, _, t) =>
            {
                if (r.Prompt == "Do b.") await Task.Delay(Timeout.Infinite, t).ConfigureAwait(false);
                await SolveAsync(r).ConfigureAwait(false);
                return "";
            });
            PackEvaluation e = await RunAsync(Request(new RunSettings { StepTimeoutSeconds = 2 }, Tasks("a", "b").Valid()), agent, token).ConfigureAwait(false);
            CoreAssert.True(!e.Complete, "incomplete");
            PackAssert.Contains(e.StopReason, "2 seconds", "reason");
            CoreAssert.Equal("1,0", String.Join(",", e.Packs[0].Tasks.Select(t => t.Trials.Count)), "the finished trial counts; the other has no result");
            CoreAssert.Equal(1.0, e.Packs[0].PassRate, "pass rate over graded tasks");
        }

        private static async Task CancelAsync(CancellationToken token)
        {
            IWorkspace root = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (root.ConfigureAwait(false))
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                FakeAgent agent = Hanging();
                PackEvaluationRequest request = Request(new RunSettings { Trials = 5 }, Tasks("a", "b").Valid());
                request.Workspaces = new LocalWorkspaceProvider { RootDirectory = root.LocalPath };
                Task<PackEvaluation> run = RunAsync(request, agent, stop.Token);
                await PackAssert.UntilAsync(() => agent.Calls == 4, "four trials to start").ConfigureAwait(false);
                await stop.CancelAsync().ConfigureAwait(false);
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => run, "canceled").ConfigureAwait(false);
                CoreAssert.Equal(0, Directory.GetFileSystemEntries(root.LocalPath!).Length, "workspaces");
                CoreAssert.Equal(4, agent.Calls, "no trial starts afterwards");
            }
        }

        private static async Task ConcurrencyAsync(CancellationToken token)
        {
            Dictionary<string, int> running = new Dictionary<string, int>(StringComparer.Ordinal);
            Dictionary<string, int> most = new Dictionary<string, int>(StringComparer.Ordinal);
            // Held until the step is full, so that a slow computer cannot keep the trials from overlapping. More than five would still show.
            TaskCompletionSource full = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            int now = 0;
            FakeAgent agent = new FakeAgent(async (r, _, t) =>
            {
                string[] keys = new string[] { r.Prompt, r.Prompt.StartsWith("Do s", StringComparison.Ordinal) ? "small" : "other" };
                lock (running)
                {
                    if (++now >= 5) full.TrySetResult();
                    foreach (string k in keys)
                    {
                        running[k] = running.GetValueOrDefault(k) + 1;
                        most[k] = Math.Max(most.GetValueOrDefault(k), running[k]);
                    }
                }
                await Task.WhenAny(full.Task, Task.Delay(20000, t)).ConfigureAwait(false);
                await Task.Delay(30, t).ConfigureAwait(false);
                lock (running)
                {
                    now--;
                    foreach (string k in keys) running[k]--;
                }
                return "";
            });
            RunProfile profile = new RunProfile();
            StepProfile step = new StepProfile { Settings = new RunSettings { Concurrency = 5, Trials = 6 } };
            step.For(SettingScopeEnum.Pack, "small").Concurrency = 3;
            step.For(SettingScopeEnum.Task, "small/s1").Concurrency = 1;
            profile.Steps[RunStepEnum.Packs] = step;
            PackBuilder other = Tasks("o1", "o2");
            other.Id = "other";
            PackEvaluation e = await RunAsync(new PackEvaluationRequest { Packs = new List<TaskPack> { Tasks("s1", "s2").Valid(), other.Valid() }, Profile = profile }, agent, token).ConfigureAwait(false);
            CoreAssert.Equal(24, agent.Calls, "all trials ran");
            CoreAssert.True(e.Complete, "complete");
            CoreAssert.Equal(5, agent.MostRunning, "step");
            CoreAssert.True(most["small"] <= 3 && most["Do s1."] == 1, "pack " + most["small"] + ", task " + most["Do s1."]);
        }

        private static async Task MissingToolAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder { Extra = "'toolchain':[{'name':'magic','executable':'waffle-no-such-program'}]," }.Task("t", "{'type':'command','commands':[{'executable':'waffle-no-such-program'}]}");
            FakeAgent agent = Solver();
            PackEvaluation e = await new TaskPackEvaluator { AllowCommands = true }.EvaluatePacksAsync(Request(null, b.Valid()), agent, token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, e.Packs[0].Tasks[0].Trials[0]);
            CoreAssert.True(!e.Packs[0].Tasks[0].Trials[0].SubjectError, "not the subject's fault");
            CoreAssert.Equal(0, agent.Calls, "no tokens are spent");
            CoreAssert.True(e.Packs[0].PassRate == null && e.Packs[0].IntervalLow == null && e.Packs[0].CouldNotRun == 1, "no pass rate");
        }

        private static async Task NoWorkspaceAsync(CancellationToken token)
        {
            IWorkspace root = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (root.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(root, "file", "x").ConfigureAwait(false);
                PackEvaluationRequest request = Request(null, Tasks("a").Valid());
                request.Workspaces = new LocalWorkspaceProvider { RootDirectory = Path.Combine(root.LocalPath!, "file") };
                PackEvaluation e = await RunAsync(request, Solver(), token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, e.Packs[0].Tasks[0].Trials[0]);
            }
        }

        private static async Task NotGradedAsync(CancellationToken token)
        {
            TaskPack pack = Tasks("a").Add("r.md", "r").Task("b", "{'type':'rubric','rubric':'r.md'}").Valid();
            PackResult p = (await RunAsync(Request(null, pack), Solver(), token).ConfigureAwait(false)).Packs[0];
            CoreAssert.Equal("1,1,1", p.Passed + "," + p.NotGraded + "," + p.GradedTasks, "counts");
            CoreAssert.Equal(1.0, p.PassRate, "rate without the rubric");
            CoreAssert.True(p.Tasks[1].PassRate == null, "no rate for the rubric");
            PackEvaluation judged = await new TaskPackEvaluator { Judge = new FakeJudge() }.EvaluatePacksAsync(Request(null, pack), Solver(), token).ConfigureAwait(false);
            CoreAssert.Equal(0.5, judged.Packs[0].PassRate, "with a judge that says no");
        }

        private static async Task UnexpectedAsync(CancellationToken token)
        {
            IWorkspace root = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (root.ConfigureAwait(false))
            {
                PackEvaluationRequest request = Request(new RunSettings { Trials = 3 }, Tasks("a").Valid());
                request.Workspaces = new LocalWorkspaceProvider { RootDirectory = root.LocalPath };
                await PackAssert.ThrowsAsync<FormatException>(() => RunAsync(request, new FakeAgent((_, _, _) => throw new FormatException("bug")), token), "a bug is not hidden").ConfigureAwait(false);
                CoreAssert.Equal(0, Directory.GetFileSystemEntries(root.LocalPath!).Length, "workspaces");
            }
        }

        private static async Task JsonAsync(CancellationToken token)
        {
            PackEvaluation e = await RunAsync(Request(null, Tasks("a").Valid()), Solver(), token).ConfigureAwait(false);
            string json = JsonSerializer.Serialize(e, PackJsonContext.Default.PackEvaluation);
            foreach (string part in new string[] { "\"complete\"", "\"passRate\"", "\"outcome\": \"passed\"", "\"grader\": \"byteComparison\"", "\"kind\": \"modified\"", "\"contentHash\": \"sha256:" })
                PackAssert.Contains(json.Replace("\":\"", "\": \"", StringComparison.Ordinal), part, "JSON");
            PackEvaluation back = JsonSerializer.Deserialize(json, PackJsonContext.Default.PackEvaluation)!;
            CoreAssert.Equal(json, JsonSerializer.Serialize(back, PackJsonContext.Default.PackEvaluation), "reads back the same");
        }

        private static async Task BadRequestsAsync(CancellationToken token)
        {
            TaskPack pack = Tasks("a").Valid();
            await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => RunAsync(Request(null, pack, pack), Solver(), token), "twice").ConfigureAwait(false);
            await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => RunAsync(Request(null, new PackBuilder().Load()), Solver(), token), "invalid").ConfigureAwait(false);
            PackEvaluationRequest request = Request(null, pack);
            request.Tasks.Add("a");
            await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => RunAsync(request, Solver(), token), "a task without its pack").ConfigureAwait(false);
            await PackAssert.ThrowsAsync<ArgumentNullException>(() => RunAsync(null!, Solver(), token), "null request").ConfigureAwait(false);
            await PackAssert.ThrowsAsync<ArgumentNullException>(() => RunAsync(request, null!, token), "null subject").ConfigureAwait(false);
        }
    }
}

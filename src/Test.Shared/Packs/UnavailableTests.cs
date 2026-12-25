namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Workspaces;

    /// <summary>
    /// Workspaces that cannot be reached. Each test repeats its work once for every operation on the workspace and lets that
    /// one fail, alone or with everything after it.
    /// </summary>
    public static class UnavailableTests
    {
        private const string _Suite = "WorkspaceUnavailable";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Workspaces out of reach", new List<TestCaseDescriptor>
            {
                Case("Prepare", "Wherever preparing loses the workspace, the task has a problem and nothing is thrown", PrepareAsync),
                Case("Grade", "Wherever grading or restoring loses it, the task is couldNotRun without a score", GradeAsync),
                Case("Run", "Wherever a pack run loses it, the trial is couldNotRun and the others go on", RunAsync),
                Case("Subject", "An agent that loses its workspace is not at fault", SubjectAsync),
                Case("Validate", "Wherever validation loses it, the pack stays valid and the check is not complete", ValidateAsync),
                Case("Create", "A workspace that cannot be reached to create it is couldNotRun", CreateAsync),
                Case("SubjectsDoing", "A file that is in the way is still the subject's failure", SubjectsDoingAsync),
                Case("RestoreGivesUp", "Restoring stops asking a workspace that stays away and lists what is left", RestoreGivesUpAsync),
                Case("Cancel", "Cancellation wins over a lost workspace", CancelAsync),
                Case("Message", "The exception keeps its cause and is a SandboxException", MessageAsync, false)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body, bool shell = true)
        {
            return new TestCaseDescriptor(_Suite, id, name, body, skipReason: shell ? PackBuilder.NeedsShell : null);
        }

        private static TaskPackEvaluator Allowed()
        {
            return new TaskPackEvaluator { AllowCommands = true, ValidationConcurrency = 1 };
        }

        private static TaskPack Pack()
        {
            PackBuilder b = new PackBuilder().Add("fixture/value.txt", "new\n").Add("fixture/tests.sh", "grep -q new value.txt\n").Add("want/value.txt", "new\n")
                .Add("hidden/tests.sh", "grep -q new value.txt\n").Add("hidden/extra.txt", "x").Add("setup/more.txt", "m");
            b.Extra = "'toolchain':[{'name':'sh','executable':'sh','arguments':['-c','true']}],'checks':{'test':[{'executable':'sh','arguments':['tests.sh']}]},";
            string run = "'commands':[{'executable':'sh','arguments':['tests.sh']}]";
            b.Task("command", "{'type':'command','overlay':'hidden'," + run + "}", ",'setup':'setup'");
            b.Task("mutation", "{'type':'mutation','overlay':'hidden'," + run + ",'mutants':[{'id':'one','file':'value.txt','find':'new','replace':'old'},{'id':'two','file':'value.txt','find':'new','replace':'odd'}]}");
            b.Task("bytes", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'want/value.txt'}]}");
            return b.Valid();
        }

        /// <summary>
        /// Throws at the chosen operation, counted from 1 over every workspace that uses it.
        /// </summary>
        private sealed class Outage
        {
            private readonly int _At;
            private readonly bool _Lasting;
            private int _Count = 0;

            internal string? Hit { get; private set; }

            internal int Count
            {
                get { return Volatile.Read(ref _Count); }
            }

            internal bool Armed { get; set; } = true;

            internal Outage(int at, bool lasting)
            {
                _At = at;
                _Lasting = lasting;
            }

            internal void Before(string operation)
            {
                if (!Armed) return;
                int n = Interlocked.Increment(ref _Count);
                if (n != _At && !(_Lasting && n > _At)) return;
                Hit ??= operation;
                throw new WorkspaceUnavailableException("connection lost at " + operation);
            }
        }

        private sealed class Provider : IWorkspaceProvider
        {
            private readonly Outage _Outage;
            private readonly string _Label;

            internal Provider(Outage outage, string label = "")
            {
                _Outage = outage;
                _Label = label;
            }

            public async Task<IWorkspace> CreateAsync(string label, CancellationToken token)
            {
                IWorkspace inner = await new LocalWorkspaceProvider().CreateAsync(label, token).ConfigureAwait(false);
                return label.EndsWith(_Label, StringComparison.Ordinal) ? new HookedWorkspace(inner) { Before = _Outage.Before } : inner;
            }
        }

        // Runs the work without an outage to count the operations, then once for each operation and kind of outage.
        private static async Task EachAsync(Func<Outage, string, Task> work)
        {
            Outage none = new Outage(0, false);
            await work(none, "no outage").ConfigureAwait(false);
            int total = none.Count;
            CoreAssert.True(total > 0, "nothing was counted");
            foreach (bool lasting in new[] { false, true })
            {
                for (int at = 1; at <= total; at++)
                {
                    Outage outage = new Outage(at, lasting);
                    await work(outage, (lasting ? "gone from" : "away at") + " operation " + at + " of " + total).ConfigureAwait(false);
                    CoreAssert.True(outage.Hit != null, "operation " + at + " did not happen");
                }
            }
        }

        private static async Task PrepareAsync(CancellationToken token)
        {
            TaskPack pack = Pack();
            await EachAsync(async (outage, what) =>
            {
                HookedWorkspace w = new HookedWorkspace(await PackAssert.NewAsync(token).ConfigureAwait(false)) { Before = outage.Before };
                PreparedTask t = await Allowed().PrepareTaskAsync(pack, "command", w, token).ConfigureAwait(false);
                if (outage.Hit == null) CoreAssert.True(t.Problem == null, what + ": " + t.Problem);
                else PackAssert.Contains(t.Problem, "the workspace could not be reached: connection lost", what);
                CoreAssert.Equal("Do command.", t.Prompt, "the prompt is there anyway");
                outage.Armed = false;
                await w.DisposeAsync().ConfigureAwait(false);
            }).ConfigureAwait(false);
        }

        private static async Task GradeAsync(CancellationToken token)
        {
            TaskPack pack = Pack();
            foreach (string task in new[] { "command", "mutation", "bytes" })
            {
                await EachAsync(async (outage, what) =>
                {
                    outage.Armed = false;
                    HookedWorkspace w = new HookedWorkspace(await PackAssert.NewAsync(token).ConfigureAwait(false)) { Before = outage.Before };
                    await Allowed().PrepareTaskAsync(pack, task, w, token).ConfigureAwait(false);
                    outage.Armed = true;
                    TaskResult r = await Allowed().GradeTaskAsync(pack, task, w, "", token).ConfigureAwait(false);
                    outage.Armed = false;
                    if (outage.Hit == null) CoreAssert.True(r.Outcome == TaskOutcomeEnum.Passed, task + ", " + what + ": " + r.Reason);
                    else
                    {
                        CoreAssert.True(r.Outcome == TaskOutcomeEnum.CouldNotRun && r.Score == null && !r.SubjectError, task + ", " + what + ": " + r.Outcome + " " + r.Score);
                        PackAssert.Contains(r.Reason, "the workspace could not be reached: ", task + ", " + what);
                    }
                    if (outage.Hit != null && outage.Count > 0 && r.RestoreProblems.Count == 0)
                        CoreAssert.Equal("new\n", await PackAssert.ReadAsync(w, "value.txt").ConfigureAwait(false), task + ", " + what + ": no problem was listed, so the file must be back");
                    await w.DisposeAsync().ConfigureAwait(false);
                }).ConfigureAwait(false);
            }
        }

        private static async Task RunAsync(CancellationToken token)
        {
            TaskPack pack = Pack();
            await EachAsync(async (outage, what) =>
            {
                PackEvaluationRequest q = new PackEvaluationRequest
                {
                    Packs = new List<TaskPack> { pack },
                    Tasks = new List<string> { "small/command", "small/bytes" },
                    Settings = new RunSettings { Trials = 1, Concurrency = 1 },
                    Workspaces = new Provider(outage, "command")
                };
                PackEvaluation e = await Allowed().EvaluatePacksAsync(q, new FakeAgent((r, n, t) => Task.FromResult("")), token).ConfigureAwait(false);
                TaskResult command = e.Packs[0].Tasks.Single(t => t.Task == "command").Trials.Single();
                TaskResult other = e.Packs[0].Tasks.Single(t => t.Task == "bytes").Trials.Single();
                CoreAssert.True(e.Complete && other.Outcome == TaskOutcomeEnum.Passed, what + ": the other task " + other.Outcome);
                CoreAssert.True(command.Outcome != TaskOutcomeEnum.Failed && !command.SubjectError && e.Packs[0].PassRate == 1, what + ": " + command.Outcome + " " + command.Reason);
                // What happened after the verdict, or only lists the changes, does not take the verdict away.
                bool late = outage.Hit == null || outage.Hit == "dispose" || (outage.Hit == "snapshot" && command.Attempts == 1);
                if (!late) PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, command);
                if (outage.Hit == null) PackAssert.Outcome(TaskOutcomeEnum.Passed, command);
                if (outage.Hit == "dispose") PackAssert.Contains(String.Join(";", e.Warnings), "could not be removed", what);
            }).ConfigureAwait(false);
        }

        private static async Task SubjectAsync(CancellationToken token)
        {
            Outage none = new Outage(0, false);
            PackEvaluationRequest q = new PackEvaluationRequest { Packs = new List<TaskPack> { Pack() }, Tasks = new List<string> { "small/bytes" }, Settings = new RunSettings { Trials = 2, Concurrency = 1, MaxRetries = 3 }, Workspaces = new Provider(none) };
            FakeAgent agent = new FakeAgent(async (r, n, t) =>
            {
                if (n == 1) ((HookedWorkspace)r.Workspace!).Before = o => throw new WorkspaceUnavailableException("connection lost");
                await PackAssert.WriteAsync(r.Workspace!, "value.txt", "new\n").ConfigureAwait(false);
                return "";
            });
            PackEvaluation e = await Allowed().EvaluatePacksAsync(q, agent, token).ConfigureAwait(false);
            List<TaskResult> trials = e.Packs[0].Tasks[0].Trials;
            CoreAssert.True(trials[0].Outcome == TaskOutcomeEnum.CouldNotRun && !trials[0].SubjectError && trials[0].Attempts == 1, trials[0].Outcome + " " + trials[0].Reason);
            PackAssert.Contains(trials[0].Reason, "could not be reached", "reason");
            CoreAssert.True(e.Complete && e.Packs[0].PassRate == 1 && e.Packs[0].CouldNotRun == 1 && e.Packs[0].Passed == 1, "the pass rate leaves it out");
        }

        private static async Task ValidateAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder().Add("fixture/tests.sh", "exit 0\n").Add("hidden/tests.sh", "grep -q new value.txt\n").Add("solved/value.txt", "new\n");
            b.Extra = "'checks':{'test':[{'executable':'sh','arguments':['tests.sh']}]},";
            b.Task("t", "{'type':'command','overlay':'hidden','commands':[{'executable':'sh','arguments':['tests.sh']}]}", ",'reference':{'overlay':'solved'}");
            TaskPack pack = b.Valid();
            await EachAsync(async (outage, what) =>
            {
                PackValidationResult r = await Allowed().ValidatePackAsync(pack, new Provider(outage), token).ConfigureAwait(false);
                CoreAssert.True(r.Valid, what + ": " + String.Join("; ", r.Problems.Select(p => p.ToString())));
                bool fine = outage.Hit == null || outage.Hit == "dispose";
                if (outage.Hit == null) CoreAssert.True(r.Complete, what);
                if (!fine) CoreAssert.True(!r.Complete && (r.ChecksCouldNotRun != null || r.Tasks[0].CouldNotRun != null), what + " is complete");
            }).ConfigureAwait(false);
        }

        private sealed class Unreachable : IWorkspaceProvider
        {
            public Task<IWorkspace> CreateAsync(string label, CancellationToken token)
            {
                throw new WorkspaceUnavailableException("no route to host");
            }
        }

        private static async Task CreateAsync(CancellationToken token)
        {
            PackEvaluationRequest q = new PackEvaluationRequest { Packs = new List<TaskPack> { Pack() }, Settings = new RunSettings { Trials = 1 }, Workspaces = new Unreachable() };
            FakeAgent agent = new FakeAgent((r, n, t) => Task.FromResult(""));
            PackEvaluation e = await Allowed().EvaluatePacksAsync(q, agent, token).ConfigureAwait(false);
            CoreAssert.True(e.Complete && e.Packs[0].CouldNotRun == 3 && e.Packs[0].PassRate == null && agent.Calls == 0, "could not run: " + e.Packs[0].CouldNotRun);
            PackValidationResult v = await Allowed().ValidatePackAsync(Pack(), new Unreachable(), token).ConfigureAwait(false);
            CoreAssert.True(!v.Complete && v.Tasks.Count == 3 && v.Tasks.All(t => t.CouldNotRun!.Contains("no route", StringComparison.Ordinal)), "each task says why");
            PackAssert.Contains(v.ChecksCouldNotRun, "no route", "checks");
        }

        private static async Task SubjectsDoingAsync(CancellationToken token)
        {
            HookedWorkspace w = new HookedWorkspace(await PackAssert.NewAsync(token).ConfigureAwait(false));
            await using (w.ConfigureAwait(false))
            {
                TaskPack pack = Pack();
                await Allowed().PrepareTaskAsync(pack, "bytes", w, token).ConfigureAwait(false);
                w.Before = o => throw new SandboxException("a folder is in the way");
                TaskResult r = await Allowed().GradeTaskAsync(pack, "bytes", w, "", token).ConfigureAwait(false);
                w.Before = null;
                PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
                CoreAssert.Equal((double?)0, r.Score, "score");
            }
        }

        private static async Task RestoreGivesUpAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder();
            for (int i = 0; i < 20; i++) b.Add("hidden/f" + i + ".txt", "x");
            TaskPack pack = b.Task("t", "{'type':'command','overlay':'hidden','commands':[" + PackBuilder.Sh("true") + "]}").Valid();
            HookedWorkspace w = new HookedWorkspace(await PackAssert.NewAsync(token).ConfigureAwait(false));
            await using (w.ConfigureAwait(false))
            {
                await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                int asked = 0;
                w.Before = o =>
                {
                    if (o != "delete") return;
                    asked++;
                    throw new WorkspaceUnavailableException("away");
                };
                TaskResult r = await Allowed().GradeTaskAsync(pack, "t", w, "", token).ConfigureAwait(false);
                w.Before = null;
                PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
                CoreAssert.Equal("3,20", asked + "," + r.RestoreProblems.Count, "asked, and files listed");
            }
        }

        private static async Task CancelAsync(CancellationToken token)
        {
            HookedWorkspace w = new HookedWorkspace(await PackAssert.NewAsync(token).ConfigureAwait(false));
            await using (w.ConfigureAwait(false))
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                TaskPack pack = Pack();
                await Allowed().PrepareTaskAsync(pack, "command", w, token).ConfigureAwait(false);
                w.BeforeRun = c =>
                {
                    stop.Cancel();
                    w.Before = o => throw new WorkspaceUnavailableException("away");
                    stop.Token.ThrowIfCancellationRequested();
                };
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => Allowed().GradeTaskAsync(pack, "command", w, "", stop.Token), "canceled").ConfigureAwait(false);
                w.Before = null;
            }
        }

        private static Task MessageAsync(CancellationToken token)
        {
            TimeoutException inner = new TimeoutException("slow");
            SandboxException ex = new WorkspaceUnavailableException("away", inner);
            CoreAssert.True(ex.Message == "away" && ex.InnerException == inner && new WorkspaceUnavailableException("x").InnerException == null, "constructors");
            return Task.CompletedTask;
        }
    }
}

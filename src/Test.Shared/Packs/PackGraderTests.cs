namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Workspaces;

    /// <summary>
    /// Task graders: outcomes, evidence, hidden files and restoration after failure and cancellation.
    /// </summary>
    public static class PackGraderTests
    {
        private const string _Suite = "PackGraders";
        private const string _Mark = "\ufeff";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? shell = PackBuilder.NeedsShell;
            return new TestSuiteDescriptor(_Suite, "Task pack graders", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NotAllowed", "Nothing runs a command before it is allowed", NotAllowedAsync),
                new TestCaseDescriptor(_Suite, "Prepare", "Preparing writes fixture then setup and builds the prompt with attachments", PrepareAsync),
                new TestCaseDescriptor(_Suite, "Command", "Commands run in order, stop at the first failure and score what passed", CommandAsync, null, shell),
                new TestCaseDescriptor(_Suite, "CommandOverlay", "Hidden files replace the agent's, and are gone afterwards", OverlayAsync, null, shell),
                new TestCaseDescriptor(_Suite, "CommandTimeout", "A command that hangs fails", CommandTimeoutAsync, null, shell),
                new TestCaseDescriptor(_Suite, "MissingTool", "A missing tool is couldNotRun; a missing workspace program is failed", MissingToolAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Mutation", "Every mutant must be killed", MutationAsync, null, shell),
                new TestCaseDescriptor(_Suite, "MutantTextGone", "A mutant whose text or file is gone survives", MutantGoneAsync, null, shell),
                new TestCaseDescriptor(_Suite, "MutantCrlf", "A mutant applies to a CRLF file and keeps its other bytes", MutantCrlfAsync, null, shell),
                new TestCaseDescriptor(_Suite, "RestoreOnCancel", "Cancellation restores the overlay and the mutated file", RestoreCancelAsync, null, shell),
                new TestCaseDescriptor(_Suite, "RestoreOnFailure", "A failed write still restores the files before it", RestoreFailureAsync, null, shell),
                new TestCaseDescriptor(_Suite, "RestoreProblem", "A file that cannot be restored is reported", RestoreProblemAsync, null, shell),
                new TestCaseDescriptor(_Suite, "LinkInTheWay", "An agent that replaces a folder with a link fails, and nothing outside changes", LinkAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Bytes", "Byte comparison names marks, line endings and content", BytesAsync),
                new TestCaseDescriptor(_Suite, "SeededSections", "Findings under headings: matches, false positives and verdicts", SeededAsync),
                new TestCaseDescriptor(_Suite, "SeededList", "Without sections each list item is a finding", SeededListAsync),
                new TestCaseDescriptor(_Suite, "Rubric", "A judge decides; without one the task is notGraded; empty output fails", RubricAsync),
                new TestCaseDescriptor(_Suite, "RubricSchema", "JSON is checked before the judge is asked", RubricSchemaAsync),
                new TestCaseDescriptor(_Suite, "Validate", "Validation finds tasks that pass untouched, fail with their reference or have none", ValidateAsync, null, shell),
                new TestCaseDescriptor(_Suite, "ValidateChecks", "Validation reports a fixture that fails its own checks, and missing tools as incomplete", ValidateChecksAsync, null, shell),
                new TestCaseDescriptor(_Suite, "ValidateCancel", "Canceling a validation stops it and leaves no workspace", ValidateCancelAsync, null, shell),
                new TestCaseDescriptor(_Suite, "BadCalls", "Invalid packs, unknown tasks and null arguments are refused", BadCallsAsync)
            });
        }

        private static TaskPackEvaluator Allowed()
        {
            return new TaskPackEvaluator { AllowCommands = true };
        }

        private static async Task<TaskResult> GradeAsync(TaskPack pack, Func<IWorkspace, Task>? work, string output, CancellationToken token, TaskPackEvaluator? evaluator = null)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                TaskPackEvaluator e = evaluator ?? Allowed();
                string task = pack.Manifest.Tasks[0].Id;
                await e.PrepareTaskAsync(pack, task, w, token).ConfigureAwait(false);
                if (work != null) await work(w).ConfigureAwait(false);
                WorkspaceSnapshot before = await w.SnapshotAsync(token).ConfigureAwait(false);
                TaskResult r = await e.GradeTaskAsync(pack, task, w, output, token).ConfigureAwait(false);
                List<WorkspaceChange> changes = before.ChangesTo(await w.SnapshotAsync(token).ConfigureAwait(false));
                CoreAssert.Equal("", String.Join(",", changes.Select(c => c.Path)), "grading leaves the files as they were");
                CoreAssert.Equal(0, r.RestoreProblems.Count, "restore problems");
                return r;
            }
        }

        private static async Task NotAllowedAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder { Extra = "'toolchain':[{'name':'sh','executable':'sh','arguments':['-c','touch probed']}]," }.Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("touch ran") + "]}").Valid();
            TaskPackEvaluator e = new TaskPackEvaluator();
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                PreparedTask p = await e.PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                CoreAssert.True(!p.ToolchainChecked && p.Problem == null, "tools are not probed");
                CommandsNotAllowedException ex = await PackAssert.ThrowsAsync<CommandsNotAllowedException>(() => e.GradeTaskAsync(pack, "t", w, "", token), "grading").ConfigureAwait(false);
                PackAssert.Contains(ex.Message, pack.ContentHash, "the message has the hash");
                CoreAssert.Equal("value.txt", String.Join(",", Directory.GetFileSystemEntries(w.LocalPath!).Select(Path.GetFileName)), "no command ran");
            }
            PackValidationResult v = await e.ValidatePackAsync(pack, new LocalWorkspaceProvider(), token).ConfigureAwait(false);
            CoreAssert.True(v.Tasks.Single().Skipped && !v.Complete, "validation skips it");
            FakeAgent agent = new FakeAgent((_, _, _) => Task.FromResult(""));
            await PackAssert.ThrowsAsync<CommandsNotAllowedException>(() => e.EvaluatePacksAsync(new PackEvaluationRequest { Packs = new List<TaskPack> { pack } }, agent, token), "run").ConfigureAwait(false);
            CoreAssert.Equal(0, agent.Calls, "the agent was not started");
        }

        private static async Task PrepareAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("fixture/keep.txt", "k").Add("setup/value.txt", "from setup").Add("notes/a.md", "has ``` inside").Add("notes/b.diff", "+x\n").Add("r.md", "r")
                .Task("t", "{'type':'rubric','rubric':'r.md'}", ",'setup':'setup','system':'Be brief.','labels':{'k':'v'},'timeoutSeconds':9,'attachments':['notes/a.md','notes/b.diff']").Valid();
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                PreparedTask p = await new TaskPackEvaluator().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                CoreAssert.Equal("from setup", await PackAssert.ReadAsync(w, "value.txt").ConfigureAwait(false), "setup wins");
                CoreAssert.Equal("k", await PackAssert.ReadAsync(w, "keep.txt").ConfigureAwait(false), "fixture");
                CoreAssert.Equal(2, (await w.SnapshotAsync(token).ConfigureAwait(false)).Files.Count, "nothing else, such as the rubric, is in the workspace");
                CoreAssert.Equal("Do t.\n\na.md:\n\n````\nhas ``` inside\n````\n\nb.diff:\n\n```diff\n+x\n```", p.Prompt, "prompt");
                CoreAssert.Equal("Be brief.|v|9|" + pack.ContentHash, p.System + "|" + p.Labels["k"] + "|" + p.TimeoutSeconds + "|" + p.ContentHash, "the rest");
            }
        }

        private static async Task CommandAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("true") + "," + PackBuilder.Sh("echo why; grep -q new value.txt") + "," + PackBuilder.Sh("exit 3", ",'expectedExitCode':3") + "]}").Valid();
            TaskResult bad = await GradeAsync(pack, null, "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, bad);
            CoreAssert.Equal(2, bad.Commands.Count, "the third did not run");
            CoreAssert.True(Math.Abs(bad.Score!.Value - 1.0 / 3) < 1e-9, "one of three");
            PackAssert.Contains(bad.Reason, "exit code 1", "reason");
            PackAssert.Contains(bad.Commands[1].Output, "why", "output");
            TaskResult good = await GradeAsync(pack, w => PackAssert.WriteAsync(w, "value.txt", "new\n"), "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Passed, good);
            CoreAssert.Equal(1.0, good.Score, "score");
        }

        private static async Task OverlayAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("fixture/test.sh", "exit 1\n").Add("hidden/test.sh", "grep -q new value.txt && test -f extra/data\n").Add("hidden/extra/data", "x")
                .Task("t", "{'type':'command','overlay':'hidden','commands':[{'executable':'sh','arguments':['test.sh']}]}").Valid();
            TaskResult cheat = await GradeAsync(pack, w => PackAssert.WriteAsync(w, "test.sh", "exit 0\n"), "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, cheat);
            TaskResult good = await GradeAsync(pack, w => PackAssert.WriteAsync(w, "value.txt", "new\n"), "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Passed, good);
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(pack, async w =>
            {
                await PackAssert.WriteAsync(w, "value.txt", "new\n").ConfigureAwait(false);
                await w.DeleteAsync("test.sh", token).ConfigureAwait(false);
            }, "", token).ConfigureAwait(false));
        }

        private static async Task CommandTimeoutAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("sleep 60", ",'timeoutSeconds':1") + "]}").Valid();
            TaskResult r = await GradeAsync(pack, null, "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
            CoreAssert.True(r.Commands.Single().TimedOut, "marked");
            PackAssert.Contains(r.Reason, "ran out of time", "reason");
        }

        private static async Task MissingToolAsync(CancellationToken token)
        {
            string absent = "{'type':'command','commands':[{'executable':'waffle-no-such-program'}]}";
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, await GradeAsync(new PackBuilder().Task("t", absent).Valid(), null, "", token).ConfigureAwait(false));
            string tools = "'toolchain':[{'name':'magic','executable':'waffle-no-such-program','hint':'get it at the shop'},{'name':'sh','executable':'sh','arguments':['-c','true']}],";
            TaskResult r = await GradeAsync(new PackBuilder { Extra = tools }.Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("true") + "]}").Valid(), null, "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
            PackAssert.Contains(r.Reason, "magic (get it at the shop)", "names the tool and the hint");
            CoreAssert.True(r.Score == null, "no score");
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(new PackBuilder { Extra = tools }.Task("t", "{'type':'command','commands':[" + PackBuilder.Sh("true") + "]}", ",'toolchain':['sh']").Valid(), null, "", token).ConfigureAwait(false));
            // The agent deleted the script that the fixture has.
            TaskPack own = new PackBuilder().Add("fixture/run.sh", "x").Task("t", "{'type':'command','commands':[{'executable':'./run.sh'}]}").Valid();
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(own, w => w.DeleteAsync("run.sh", token), "", token).ConfigureAwait(false));
        }

        private static PackBuilder Mutants()
        {
            return new PackBuilder().Add("fixture/code.txt", "first=1\nsecond=2\nfirst=1\n")
                .Task("t", "{'type':'mutation','commands':[{'executable':'sh','arguments':['tests.sh']}],'mutants':[{'id':'a','file':'code.txt','find':'first=1','replace':'first=9'},{'id':'b','file':'code.txt','find':'second=2','replace':''}]}")
                .Add("fixture/tests.sh", "exit 0\n");
        }

        private static async Task MutationAsync(CancellationToken token)
        {
            TaskPack pack = Mutants().Valid();
            TaskResult none = await GradeAsync(pack, null, "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, none);
            CoreAssert.Equal(0.0, none.Score, "none killed");
            TaskResult half = await GradeAsync(pack, w => PackAssert.WriteAsync(w, "tests.sh", "test \"$(head -1 code.txt)\" = first=1\n"), "", token).ConfigureAwait(false);
            CoreAssert.Equal(0.5, half.Score, "one killed");
            CoreAssert.Equal("a:True,b:False", String.Join(",", half.Mutants.Select(m => m.Id + ":" + m.Killed)), "which");
            PackAssert.Contains(half.Reason, "b (the tests still pass)", "reason");
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(pack, w => PackAssert.WriteAsync(w, "tests.sh", "test \"$(head -1 code.txt)\" = first=1 && grep -q second=2 code.txt\n"), "", token).ConfigureAwait(false));
            TaskResult broken = await GradeAsync(pack, w => PackAssert.WriteAsync(w, "tests.sh", "exit 1\n"), "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, broken);
            CoreAssert.Equal(0, broken.Mutants.Count, "tests that always fail kill nothing");
            PackAssert.Contains(broken.Reason, "before any mutant", "reason");
        }

        private static async Task MutantGoneAsync(CancellationToken token)
        {
            string tests = "test \"$(cat code.txt)\" = anything\n";
            TaskResult gone = await GradeAsync(Mutants().Valid(), async w =>
            {
                await PackAssert.WriteAsync(w, "code.txt", "anything").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "tests.sh", tests).ConfigureAwait(false);
            }, "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, gone);
            CoreAssert.True(gone.Mutants.All(m => !m.Applied && !m.Killed), "not applied, not killed");
            PackAssert.Contains(gone.Reason, "no longer in code.txt", "reason");
            TaskResult deleted = await GradeAsync(Mutants().Valid(), w => w.DeleteAsync("code.txt", token), "", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, deleted);
            PackAssert.Contains(deleted.Reason, "code.txt is missing", "reason");
        }

        private static async Task MutantCrlfAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("fixture/code.txt", _Mark + "one\r\ntwo\r\nthree\r\n")
                .Task("t", "{'type':'mutation','commands':[" + PackBuilder.Sh("cat code.txt >> ../seen.bin; test $(grep -c two code.txt) = 1") + "],'mutants':[{'id':'m','file':'code.txt','find':'one\\ntwo','replace':'1\\n2'}]}").Valid();
            IWorkspace outer = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (outer.ConfigureAwait(false))
            {
                IWorkspace w = await new LocalWorkspaceProvider { RootDirectory = outer.LocalPath }.CreateAsync("x", token).ConfigureAwait(false);
                await using (w.ConfigureAwait(false))
                {
                    await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                    PackAssert.Outcome(TaskOutcomeEnum.Passed, await Allowed().GradeTaskAsync(pack, "t", w, "", token).ConfigureAwait(false));
                    CoreAssert.Equal(_Mark + "one\r\ntwo\r\nthree\r\n", await PackAssert.ReadAsync(w, "code.txt").ConfigureAwait(false), "restored");
                }
                CoreAssert.Equal(_Mark + "one\r\ntwo\r\nthree\r\n" + _Mark + "1\r\n2\r\nthree\r\n", await PackAssert.ReadAsync(outer, "seen.bin").ConfigureAwait(false), "the mutant kept the mark and the line endings");
            }
        }

        private static async Task RestoreCancelAsync(CancellationToken token)
        {
            PackBuilder b = Mutants().Add("hidden/tests.sh", "if grep -q first=9 code.txt; then touch mutated; sleep 60; fi\n").Add("hidden/new.txt", "n");
            b.Tasks[0] = b.Tasks[0].Replace("'type':'mutation',", "'type':'mutation','overlay':'hidden',", StringComparison.Ordinal);
            TaskPack pack = b.Valid();
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                Task<TaskResult> grading = Allowed().GradeTaskAsync(pack, "t", w, "", stop.Token);
                await PackAssert.UntilAsync(() => File.Exists(Path.Combine(w.LocalPath!, "mutated")), "the mutant to run").ConfigureAwait(false);
                PackAssert.Contains(await PackAssert.ReadAsync(w, "code.txt").ConfigureAwait(false), "first=9", "the file is changed while the mutant runs");
                await stop.CancelAsync().ConfigureAwait(false);
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => grading, "canceled").ConfigureAwait(false);
                CoreAssert.Equal("first=1\nsecond=2\nfirst=1\n", await PackAssert.ReadAsync(w, "code.txt").ConfigureAwait(false), "mutated file");
                CoreAssert.Equal("exit 0\n", await PackAssert.ReadAsync(w, "tests.sh").ConfigureAwait(false), "replaced file");
                CoreAssert.True(await PackAssert.ReadAsync(w, "new.txt").ConfigureAwait(false) == null, "added file");
            }
        }

        private static async Task RestoreFailureAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("hidden/a.txt", "a").Add("hidden/value.txt", "hidden").Add("hidden/z.txt", "z").Task("t", "{'type':'command','overlay':'hidden','commands':[" + PackBuilder.Sh("true") + "]}").Valid();
            foreach (bool cancel in new bool[] { false, true })
            {
                IWorkspace inner = await PackAssert.NewAsync(token).ConfigureAwait(false);
                HookedWorkspace w = new HookedWorkspace(inner);
                await using (w.ConfigureAwait(false))
                using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
                {
                    await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                    w.AfterWrite = path =>
                    {
                        if (path != "value.txt") return;
                        w.AfterWrite = null;
                        if (!cancel) throw new SandboxException("disk full");
                        stop.Cancel();
                    };
                    if (cancel) await PackAssert.ThrowsAsync<OperationCanceledException>(() => Allowed().GradeTaskAsync(pack, "t", w, "", stop.Token), "canceled").ConfigureAwait(false);
                    else
                    {
                        TaskResult r = await Allowed().GradeTaskAsync(pack, "t", w, "", stop.Token).ConfigureAwait(false);
                        PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
                        PackAssert.Contains(r.Reason, "disk full", "reason");
                    }
                    CoreAssert.Equal("old\n", await PackAssert.ReadAsync(w, "value.txt").ConfigureAwait(false), "a write that failed after it happened is undone");
                    CoreAssert.Equal(1, (await w.SnapshotAsync(token).ConfigureAwait(false)).Files.Count, "added files are gone");
                }
            }
        }

        private static async Task RestoreProblemAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("fixture/b.txt", "b").Add("hidden/value.txt", "hidden").Add("hidden/b.txt", "hidden").Task("t", "{'type':'command','overlay':'hidden','commands':[" + PackBuilder.Sh("true") + "]}").Valid();
            IWorkspace inner = await PackAssert.NewAsync(token).ConfigureAwait(false);
            HookedWorkspace w = new HookedWorkspace(inner);
            await using (w.ConfigureAwait(false))
            {
                await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                w.BeforeRun = _ => w.BeforeWrite = path =>
                {
                    if (path == "value.txt") throw new SandboxException("read only");
                };
                TaskResult r = await Allowed().GradeTaskAsync(pack, "t", w, "", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.Passed, r);
                CoreAssert.Equal("value.txt: read only", String.Join(",", r.RestoreProblems), "reported");
                CoreAssert.Equal("b", await PackAssert.ReadAsync(w, "b.txt").ConfigureAwait(false), "the others are restored");
            }
        }

        private static async Task LinkAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("fixture/tests/a.sh", "exit 1\n").Add("hidden/tests/a.sh", "exit 0\n").Task("t", "{'type':'command','overlay':'hidden','commands':[{'executable':'sh','arguments':['tests/a.sh']}]}").Valid();
            IWorkspace outside = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (outside.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(outside, "a.sh", "mine").ConfigureAwait(false);
                TaskResult r = await GradeAsync(pack, w =>
                {
                    Directory.Delete(Path.Combine(w.LocalPath!, "tests"), true);
                    Directory.CreateSymbolicLink(Path.Combine(w.LocalPath!, "tests"), outside.LocalPath!);
                    return Task.CompletedTask;
                }, "", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.Failed, r);
                PackAssert.Contains(r.Reason, "tests/a.sh", "reason");
                CoreAssert.Equal("mine", await PackAssert.ReadAsync(outside, "a.sh").ConfigureAwait(false), "outside");
            }
        }

        private static async Task BytesAsync(CancellationToken token)
        {
            string text = "a\r\nb\r\n";
            Func<string, string, string, Task> check = async (expected, actual, reason) =>
            {
                TaskPack pack = new PackBuilder().Add("fixture/f.txt", "start").Add("want/f.txt", expected).Task("t", "{'type':'byteComparison','files':[{'path':'f.txt','expected':'want/f.txt'}]}").Valid();
                TaskResult r = await GradeAsync(pack, w => PackAssert.WriteAsync(w, "f.txt", actual), "", token, new TaskPackEvaluator()).ConfigureAwait(false);
                PackAssert.Outcome(reason.Length < 1 ? TaskOutcomeEnum.Passed : TaskOutcomeEnum.Failed, r);
                CoreAssert.Equal(reason.Length < 1 ? "" : "f.txt: " + reason, r.Reason, "reason");
            };
            await check(_Mark + text, _Mark + text, "").ConfigureAwait(false);
            await check(_Mark + text, text, "the byte order mark was dropped").ConfigureAwait(false);
            await check(text, _Mark + text, "a byte order mark was added").ConfigureAwait(false);
            await check(_Mark + text, _Mark + "a\nb\n", "CRLF line endings became LF").ConfigureAwait(false);
            await check(_Mark + text, "a\nb\n", "the byte order mark was dropped and CRLF line endings became LF").ConfigureAwait(false);
            await check("a\nb\n", text, "LF line endings became CRLF").ConfigureAwait(false);
            await check(text, "a\r\nb\n", "some line endings changed").ConfigureAwait(false);
            await check(text, "a\r\nb", "the content differs from the expected bytes").ConfigureAwait(false);
            await check(_Mark + text, "x\n", "the content differs from the expected bytes, and the byte order mark was dropped").ConfigureAwait(false);
            await check("x", "", "the content differs from the expected bytes").ConfigureAwait(false);
            TaskPack two = new PackBuilder().Add("want/f.txt", "f").Task("t", "{'type':'byteComparison','files':[{'path':'value.txt','expected':'fixture/value.txt'},{'path':'gone.txt','expected':'want/f.txt'}]}").Valid();
            TaskResult half = await GradeAsync(two, null, "", token).ConfigureAwait(false);
            CoreAssert.Equal(0.5, half.Score, "one of two");
            CoreAssert.Equal("gone.txt: the file is missing", half.Reason, "missing");
        }

        private static TaskPack Review(string more)
        {
            return new PackBuilder { Extra = "'verdicts':['PASS','NEEDS_WORK']," }.Task("t", "{'type':'seededSet','findingSections':['Findings'],'seeded':[{'id':'loop','keywords':['index 1','off by one']},{'id':'null','keywords':['null pointer']}]" + more + "}").Valid();
        }

        private static async Task SeededAsync(CancellationToken token)
        {
            string both = "# Review\nIntro - with a dash\n\n## Findings\n\nThe defects are:\n\n1. The loop starts at Index   1.\n   - more detail\n2. A null\n   pointer is read.\n\nVERDICT: needs work\n\n## Notes\n1. The name is odd.\n";
            TaskPack pack = Review(",'expectedVerdicts':['NEEDS_WORK']");
            TaskResult r = await GradeAsync(pack, null, both, token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Passed, r);
            CoreAssert.Equal("2,0,NEEDS_WORK", r.FindingCount + "," + r.FalsePositiveCount + "," + r.Verdict, "findings, false positives, verdict");
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(pack, null, "**Findings:**\r\n\r\n- off by one\r\n- null pointer\r\n\r\n**VERDICT: NEEDS_WORK**\r\n", token).ConfigureAwait(false));
            TaskResult extra = await GradeAsync(pack, null, "## Findings\n1. off by one\n2. null pointer\n3. the moon\n\nVERDICT: NEEDS_WORK", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, extra);
            PackAssert.Contains(extra.FalsePositives.Single(), "the moon", "false positive");
            TaskResult one = await GradeAsync(pack, null, "## Findings\n1. off by one\n\nVERDICT: NEEDS_WORK", token).ConfigureAwait(false);
            CoreAssert.Equal(0.5, one.Score, "half");
            CoreAssert.Equal("null", String.Join(",", one.Missed), "missed");
            foreach (string verdict in new string[] { "", "VERDICT: PASS", "VERDICT: maybe", "VERDICT: PASS\nVERDICT: NEEDS_WORK", "```\nVERDICT: NEEDS_WORK\n```" })
            {
                TaskResult v = await GradeAsync(pack, null, "## Findings\n1. off by one\n2. null pointer\n\n" + verdict, token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.Failed, v);
                PackAssert.Contains(v.Reason, "the verdict is", "verdict " + verdict);
            }
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(pack, null, "I saw an off by one and a null pointer. VERDICT: NEEDS_WORK\nVERDICT: NEEDS_WORK", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(Review(",'matchAnywhere':true,'maxFalsePositives':1"), null, "I saw an off by one and a null pointer.\n## Findings\n1. the moon", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(Review(",'minMatched':1"), null, "## Findings\n1. off by one", token).ConfigureAwait(false));
            TaskPack clean = new PackBuilder { Extra = "'verdicts':['PASS','FAIL']," }.Task("t", "{'type':'seededSet','findingSections':['Findings'],'expectedVerdicts':['PASS']}").Valid();
            foreach (string none in new string[] { "None", "none.", "- None", "No defects found.", "N/A", "" })
                PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(clean, null, "## Findings\n\n" + none + "\n\nVERDICT: PASS\n", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(clean, null, "## Findings\n1. Something\n\nVERDICT: PASS", token).ConfigureAwait(false));
            TaskResult empty = await GradeAsync(clean, null, " \n", token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, empty);
            CoreAssert.Equal("there is no output", empty.Reason, "empty output");
        }

        private static async Task SeededListAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Task("t", "{'type':'seededSet','seeded':[{'id':'a','keywords':['alpha']},{'id':'b','keywords':['beta']}]}").Valid();
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(pack, null, "Two:\n- ALPHA is wrong\n  and long\n* beta too\n\nThat is all.", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(pack, null, "- alpha\n- beta\n- gamma", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(pack, null, "- alpha\n- beta\n- nit: gamma\n\n## Suggestions\n- delta", token).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(pack, null, "alpha and beta", token).ConfigureAwait(false));
            TaskResult many = await GradeAsync(pack, null, String.Join("\n", Enumerable.Range(0, 5000).Select(i => "- noise " + i)), token).ConfigureAwait(false);
            CoreAssert.Equal("5000,100", many.FalsePositiveCount + "," + many.FalsePositives.Count, "all are counted, some are kept");
        }

        private static async Task RubricAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("r.md", "Must be good.").Task("t", "{'type':'rubric','rubric':'r.md'}").Valid();
            FakeJudge judge = new FakeJudge();
            TaskPackEvaluator e = new TaskPackEvaluator { Judge = judge };
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(pack, null, "a good answer", token, e).ConfigureAwait(false));
            CoreAssert.Equal("Must be good.|Do t.|a good answer", judge.Received[0].Criterion + "|" + judge.Received[0].Context + "|" + judge.Received[0].Response, "what the judge sees");
            TaskResult bad = await GradeAsync(pack, null, "a bad answer", token, e).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.Failed, bad);
            CoreAssert.Equal("missing good", bad.JudgeEvidence, "evidence");
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(pack, null, "", token, e).ConfigureAwait(false));
            CoreAssert.Equal(2L, judge.Requests, "the judge is not asked about nothing");
            TaskResult none = await GradeAsync(pack, null, "good", token, new TaskPackEvaluator()).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.NotGraded, none);
            CoreAssert.True(none.Score == null, "no score");
            PackAssert.Outcome(TaskOutcomeEnum.NotGraded, await GradeAsync(pack, null, "good", token, new TaskPackEvaluator { Judge = new BrokenJudge() }).ConfigureAwait(false));
        }

        private static async Task RubricSchemaAsync(CancellationToken token)
        {
            TaskPack pack = new PackBuilder().Add("r.md", "r").Task("t", "{'type':'rubric','rubric':'r.md','outputSchema':{'type':'object','required':['good'],'properties':{'good':{'type':'integer'}}}}").Valid();
            FakeJudge judge = new FakeJudge();
            TaskPackEvaluator e = new TaskPackEvaluator { Judge = judge };
            foreach (string ok in new string[] { "{\"good\":1}", "Here:\n```json\n{\"good\":1}\n```\n", "```\n{\"draft\":1}\n```\nbetter:\n```\n{\"good\":1}\n```", "The plan is {\"good\":1} as asked." })
                PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(pack, null, ok, token, e).ConfigureAwait(false));
            long asked = judge.Requests;
            foreach (string bad in new string[] { "good", "{\"good\":\"x\"}", "{\"good\":", "[]", "{\"other\":1}", "{\"good\":\"\\ud800\"}" })
                PackAssert.Outcome(TaskOutcomeEnum.Failed, await GradeAsync(pack, null, bad, token, e).ConfigureAwait(false));
            CoreAssert.Equal(asked, judge.Requests, "the judge is not asked about wrong JSON");
        }

        private static async Task ValidateAsync(CancellationToken token)
        {
            string grader = "{'type':'command','commands':[" + PackBuilder.Sh("grep -q new value.txt") + "]}";
            PackBuilder b = new PackBuilder().Add("good/value.txt", "new").Add("bad/value.txt", "still wrong")
                .Task("good", grader, ",'reference':{'overlay':'good'}").Task("wrong", grader, ",'reference':{'overlay':'bad'}").Task("none", grader)
                .Task("easy", "{'type':'command','commands':[" + PackBuilder.Sh("true") + "]}", ",'reference':{'overlay':'good'}");
            PackValidationResult r = await Allowed().ValidatePackAsync(b.Valid(), new LocalWorkspaceProvider(), token).ConfigureAwait(false);
            CoreAssert.True(!r.Valid && !r.Complete, "invalid, and incomplete without a reference");
            CoreAssert.Equal("$.tasks[1].reference|$.tasks[2].reference|$.tasks[3]", String.Join("|", r.Problems.Select(p => p.Path)), "problems");
            PackAssert.Contains(r.Problems[2].Message, "without any work", "an easy task");
            PackValidationResult invalid = await Allowed().ValidatePackAsync(new PackBuilder().Load(), new LocalWorkspaceProvider(), token).ConfigureAwait(false);
            CoreAssert.True(!invalid.Valid && invalid.Tasks.Count == 0, "an invalid manifest runs nothing");
        }

        private static async Task ValidateChecksAsync(CancellationToken token)
        {
            string grader = "{'type':'command','commands':[" + PackBuilder.Sh("grep -q new value.txt") + "]}";
            PackBuilder b = new PackBuilder { Extra = "'checks':{'build':[" + PackBuilder.Sh("true") + "],'test':[" + PackBuilder.Sh("echo broken; exit 4") + "]}," }.Add("good/value.txt", "new").Task("good", grader, ",'reference':{'overlay':'good'}");
            PackValidationResult r = await Allowed().ValidatePackAsync(b.Valid(), new LocalWorkspaceProvider(), token).ConfigureAwait(false);
            CoreAssert.Equal("$.checks.test", r.Problems.Single().Path, "problem");
            PackAssert.Contains(r.Problems[0].Message, "broken", "output");
            b.Extra = "'toolchain':[{'name':'magic','executable':'waffle-no-such-program'}],";
            r = await Allowed().ValidatePackAsync(b.Valid(), new LocalWorkspaceProvider(), token).ConfigureAwait(false);
            CoreAssert.True(r.Valid && !r.Complete, "a missing tool is not the pack's fault, but nothing was proven");
            PackAssert.Contains(r.Tasks[0].CouldNotRun, "magic", "tool");
        }

        private static async Task ValidateCancelAsync(CancellationToken token)
        {
            PackBuilder b = new PackBuilder();
            for (int i = 0; i < 6; i++) b.Task("t" + i, "{'type':'command','commands':[" + PackBuilder.Sh("touch started; sleep 60") + "]}");
            IWorkspace root = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (root.ConfigureAwait(false))
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task<PackValidationResult> run = Allowed().ValidatePackAsync(b.Valid(), new LocalWorkspaceProvider { RootDirectory = root.LocalPath }, stop.Token);
                await PackAssert.UntilAsync(() => Directory.GetFiles(root.LocalPath!, "started", SearchOption.AllDirectories).Length > 1, "commands to start").ConfigureAwait(false);
                await stop.CancelAsync().ConfigureAwait(false);
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => run, "canceled").ConfigureAwait(false);
                CoreAssert.Equal(0, Directory.GetFileSystemEntries(root.LocalPath!).Length, "workspaces left when the call returns");
            }
        }

        private static async Task BadCallsAsync(CancellationToken token)
        {
            TaskPack good = new PackBuilder().Add("r.md", "r").Task("t", "{'type':'rubric','rubric':'r.md'}").Valid();
            TaskPackEvaluator e = new TaskPackEvaluator();
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                WaffleConfigurationException ex = await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => e.PrepareTaskAsync(good, "nope", w, token), "unknown task").ConfigureAwait(false);
                PackAssert.Contains(ex.Message, "Tasks: t", "lists the tasks");
                await PackAssert.ThrowsAsync<WaffleConfigurationException>(() => e.GradeTaskAsync(new PackBuilder().Load(), "t", w, "", token), "invalid pack").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<ArgumentNullException>(() => e.PrepareTaskAsync(null!, "t", w, token), "null pack").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<ArgumentNullException>(() => e.GradeTaskAsync(good, "t", null!, "", token), "null workspace").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<ArgumentNullException>(() => e.ValidatePackAsync(good, null!, token), "null provider").ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.Failed, await e.GradeTaskAsync(good, "t", w, null!, token).ConfigureAwait(false));
            }
        }
    }
}

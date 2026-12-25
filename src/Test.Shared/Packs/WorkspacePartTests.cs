namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Configuration;
    using Waffle.Exceptions;
    using Waffle.Packs;
    using Waffle.Workspaces;

    /// <summary>
    /// Workspaces that lack an optional part: snapshots, deletes or hashes.
    /// </summary>
    public static class WorkspacePartTests
    {
        private const string _Suite = "WorkspaceParts";
        private const string _Bytes = "{'type':'byteComparison','files':[{'path':'value.bin','expected':'want/value.bin'}]}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? shell = PackBuilder.NeedsShell;
            return new TestSuiteDescriptor(_Suite, "Optional parts of a workspace", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NoDeletes", "Without deletes the outcome stands and the files that stay are listed", NoDeletesAsync, null, shell),
                new TestCaseDescriptor(_Suite, "NoSnapshots", "Without snapshots a run warns once and grades as usual", NoSnapshotsAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Validate", "A pack validates in a workspace with only the required parts", ValidateAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Hash", "Files that cannot be read are compared by hash, with the usual evidence", token => HashAsync(false, token)),
                new TestCaseDescriptor(_Suite, "GitHash", "A git blob hash works too, in either case and with a line end", token => HashAsync(true, token), null, shell),
                new TestCaseDescriptor(_Suite, "ReadFirst", "Bytes that can be read are not hashed", ReadFirstAsync),
                new TestCaseDescriptor(_Suite, "NoHash", "A file that can be neither read nor hashed is couldNotRun", NoHashAsync),
                new TestCaseDescriptor(_Suite, "HashFails", "A hash that fails has the outcome of its reason", HashFailsAsync),
                new TestCaseDescriptor(_Suite, "Unsupported", "What a workspace cannot do is couldNotRun in every phase", UnsupportedAsync, null, shell),
                new TestCaseDescriptor(_Suite, "LocalHash", "A folder on this computer hashes exact bytes and keeps its limits", LocalHashAsync)
            });
        }

        private static TaskPackEvaluator Allowed()
        {
            return new TaskPackEvaluator { AllowCommands = true };
        }

        private static async Task<TaskResult> GradeAsync(TaskPack pack, CoreWorkspace kind, Func<IWorkspace, Task>? work, CancellationToken token)
        {
            IWorkspace w = await kind.CreateAsync("t", token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                PreparedTask t = await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                CoreAssert.True(t.Problem == null, "prepared: " + t.Problem);
                if (work != null) await work(((CoreWorkspace)w).Inner).ConfigureAwait(false);
                return await Allowed().GradeTaskAsync(pack, "t", w, "", token).ConfigureAwait(false);
            }
        }

        private static TaskPack Hidden()
        {
            return new PackBuilder().Add("hidden/value.txt", "new\n").Add("hidden/a.sh", "exit 0\n").Add("solved/done.txt", "x")
                .Task("t", "{'type':'command','overlay':'hidden','commands':[" + PackBuilder.Sh("test -f done.txt && sh a.sh") + "]}", ",'reference':{'overlay':'solved'}").Valid();
        }

        private static async Task NoDeletesAsync(CancellationToken token)
        {
            CoreWorkspace w = (CoreWorkspace)await new CoreWorkspace().CreateAsync("t", token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                await Allowed().PrepareTaskAsync(Hidden(), "t", w, token).ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "done.txt", "x").ConfigureAwait(false);
                TaskResult r = await Allowed().GradeTaskAsync(Hidden(), "t", w, "", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.Passed, r);
                CoreAssert.Equal("a.sh: stays, because this workspace cannot delete files", String.Join(",", r.RestoreProblems), "listed");
                CoreAssert.Equal("old\n", await PackAssert.ReadAsync(w, "value.txt").ConfigureAwait(false), "a replaced file is put back");
            }
        }

        private static async Task NoSnapshotsAsync(CancellationToken token)
        {
            PackEvaluationRequest q = new PackEvaluationRequest { Packs = new List<TaskPack> { Hidden() }, Settings = new RunSettings { Trials = 3, Concurrency = 3 }, Workspaces = new CoreWorkspace() };
            FakeAgent agent = new FakeAgent(async (r, n, t) =>
            {
                await PackAssert.WriteAsync(r.Workspace!, "done.txt", "x").ConfigureAwait(false);
                return "";
            });
            PackEvaluation e = await Allowed().EvaluatePacksAsync(q, agent, token).ConfigureAwait(false);
            CoreAssert.True(e.Packs[0].Passed == 3 && e.Packs[0].Tasks[0].Trials.All(t => t.Changes.Count == 0 && t.Reason.Length == 0), "graded, without changes and without a reason");
            CoreAssert.Equal(1, e.Warnings.Count(w => w.Contains("workspace on elsewhere cannot take snapshots", StringComparison.Ordinal)), "one warning: " + String.Join("; ", e.Warnings));
            q.Workspaces = new LocalWorkspaceProvider();
            e = await Allowed().EvaluatePacksAsync(q, agent, token).ConfigureAwait(false);
            CoreAssert.True(e.Warnings.Count == 0 && e.Packs[0].Tasks[0].Trials.All(t => t.Changes.Single().Path == "done.txt"), "a workspace with snapshots lists the change");
        }

        private static async Task ValidateAsync(CancellationToken token)
        {
            PackValidationResult r = await Allowed().ValidatePackAsync(Hidden(), new CoreWorkspace(), token).ConfigureAwait(false);
            CoreAssert.True(r.Valid && r.Complete, String.Join("; ", r.Problems));
        }

        private static TaskPack Bytes(byte[] expected)
        {
            PackBuilder b = new PackBuilder().Task("t", _Bytes);
            b.Files["want/value.bin"] = expected;
            return b.Valid();
        }

        private static async Task HashAsync(bool git, CancellationToken token)
        {
            byte[] mark = new byte[] { 0xEF, 0xBB, 0xBF };
            byte[] crlf = mark.Concat(Encoding.UTF8.GetBytes("a\r\nb\r\n")).ToArray();
            byte[] plain = Encoding.UTF8.GetBytes("a\nb\n");
            List<KeyValuePair<byte[], string>> cases = new List<KeyValuePair<byte[], string>>
            {
                new KeyValuePair<byte[], string>(crlf, ""),
                new KeyValuePair<byte[], string>(crlf.Skip(3).ToArray(), "the byte order mark was dropped"),
                new KeyValuePair<byte[], string>(mark.Concat(plain).ToArray(), "CRLF line endings became LF"),
                new KeyValuePair<byte[], string>(plain, "the byte order mark was dropped and CRLF line endings became LF"),
                new KeyValuePair<byte[], string>(Encoding.UTF8.GetBytes("other"), "the content differs from the expected bytes"),
                new KeyValuePair<byte[], string>(Array.Empty<byte>(), "the content differs from the expected bytes")
            };
            foreach (KeyValuePair<byte[], string> c in cases)
            {
                TaskResult r = await GradeAsync(Bytes(crlf), new HashingWorkspace { NotText = ".bin", Git = git }, w => w.WriteAsync("value.bin", c.Key, token), token).ConfigureAwait(false);
                PackFileOutcome f = r.Files.Single();
                PackAssert.Outcome(c.Value.Length < 1 ? TaskOutcomeEnum.Passed : TaskOutcomeEnum.Failed, r);
                CoreAssert.Equal(c.Value, f.Reason, "reason");
                CoreAssert.Equal(git ? 40 : 64, f.ActualHash!.Length, "length of the hash");
                CoreAssert.True(f.Matched == (f.ActualHash == f.ExpectedHash) && f.Matched == (c.Value.Length < 1), "both hashes are of one kind");
            }
            TaskResult reverse = await GradeAsync(Bytes(plain), new HashingWorkspace { NotText = ".bin", Git = git }, w => w.WriteAsync("value.bin", crlf, token), token).ConfigureAwait(false);
            CoreAssert.Equal("a byte order mark was added and LF line endings became CRLF", reverse.Files.Single().Reason, "the other way round");
            TaskResult missing = await GradeAsync(Bytes(plain), new HashingWorkspace { NotText = ".bin", Git = git }, null, token).ConfigureAwait(false);
            CoreAssert.True(missing.Outcome == TaskOutcomeEnum.Failed && missing.Files.Single().Reason == "the file is missing" && missing.Files.Single().ActualHash == null, "missing");
        }

        private static async Task ReadFirstAsync(CancellationToken token)
        {
            byte[] x = Encoding.UTF8.GetBytes("x");
            HashingWorkspace kind = new HashingWorkspace { Instead = () => throw new InvalidOperationException("must not hash") };
            PackAssert.Outcome(TaskOutcomeEnum.Passed, await GradeAsync(Bytes(x), kind, w => w.WriteAsync("value.bin", x, token), token).ConfigureAwait(false));
        }

        private static async Task NoHashAsync(CancellationToken token)
        {
            byte[] x = Encoding.UTF8.GetBytes("x");
            TaskResult r = await GradeAsync(Bytes(x), new CoreWorkspace { NotText = ".bin" }, w => w.WriteAsync("value.bin", x, token), token).ConfigureAwait(false);
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
            CoreAssert.Equal("the workspace cannot do what this task needs: value.bin is not text, and elsewhere transfers only text", r.Reason, "reason");
            CoreAssert.True(r.Score == null, "no score");
        }

        private static async Task HashFailsAsync(CancellationToken token)
        {
            byte[] x = Encoding.UTF8.GetBytes("x");
            Func<Exception, Task<TaskResult>> grade = ex => GradeAsync(Bytes(x), new HashingWorkspace { NotText = ".bin", Instead = () => throw ex }, null, token);
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, await grade(new WorkspaceUnavailableException("gone")).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, await grade(new WorkspaceUnsupportedException("no git")).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await grade(new SandboxException("it is a folder")).ConfigureAwait(false));
            PackAssert.Outcome(TaskOutcomeEnum.Failed, await grade(new WorkspacePathException("value.bin", "a link out")).ConfigureAwait(false));
        }

        private static async Task UnsupportedAsync(CancellationToken token)
        {
            TaskPack pack = Hidden();
            // Commands with variables, say, are refused.
            HookedWorkspace w = new HookedWorkspace(await PackAssert.NewAsync(token).ConfigureAwait(false));
            await using (w.ConfigureAwait(false))
            {
                w.Before = o => throw new WorkspaceUnsupportedException("no " + o);
                PackAssert.Contains((await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false)).Problem, "cannot do what this task needs: no write", "prepare");
                w.Before = null;
                await Allowed().PrepareTaskAsync(pack, "t", w, token).ConfigureAwait(false);
                w.BeforeRun = c => throw new WorkspaceUnsupportedException("no variables");
                TaskResult r = await Allowed().GradeTaskAsync(pack, "t", w, "", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
                PackAssert.Contains(r.Reason, "no variables", "grade");
                CoreAssert.Equal(0, r.RestoreProblems.Count, "files are put back anyway");
            }
            TaskPack mutants = new PackBuilder().Task("t", "{'type':'mutation','commands':[" + PackBuilder.Sh("true") + "],'mutants':[{'id':'m','file':'value.txt','find':'old','replace':'new'}]}").Valid();
            HookedWorkspace m = new HookedWorkspace(await PackAssert.NewAsync(token).ConfigureAwait(false));
            await using (m.ConfigureAwait(false))
            {
                await Allowed().PrepareTaskAsync(mutants, "t", m, token).ConfigureAwait(false);
                int writes = 0;
                m.BeforeWrite = path =>
                {
                    if (++writes == 2) throw new WorkspaceUnsupportedException("one write only");
                };
                TaskResult r = await Allowed().GradeTaskAsync(mutants, "t", m, "", token).ConfigureAwait(false);
                PackAssert.Outcome(TaskOutcomeEnum.CouldNotRun, r);
                PackAssert.Contains(r.Reason, "mutant m could not be undone", "mutant");
                CoreAssert.Equal("old\n", await PackAssert.ReadAsync(m, "value.txt").ConfigureAwait(false), "the last restore put it back");
            }
        }

        private static async Task LocalHashAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                IWorkspaceHashes h = (IWorkspaceHashes)w;
                await PackAssert.WriteAsync(w, "a/b.txt", "abc").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "empty", "").ConfigureAwait(false);
                CoreAssert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", await h.HashAsync("a/b.txt", token).ConfigureAwait(false), "sha256 of abc");
                CoreAssert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", await h.HashAsync("empty", token).ConfigureAwait(false), "sha256 of nothing");
                CoreAssert.True(await h.HashAsync("none", token).ConfigureAwait(false) == null && await h.HashAsync("none/none", token).ConfigureAwait(false) == null && h.HashKind == WorkspaceHashEnum.Sha256, "missing");
                foreach (string bad in new[] { "../x", "/etc/hosts", "" }) await PackAssert.ThrowsAsync<WorkspacePathException>(() => h.HashAsync(bad, token), bad).ConfigureAwait(false);
                using (CancellationTokenSource stop = new CancellationTokenSource())
                {
                    await stop.CancelAsync().ConfigureAwait(false);
                    await PackAssert.ThrowsAsync<OperationCanceledException>(() => h.HashAsync("empty", stop.Token), "canceled").ConfigureAwait(false);
                }
            }
            await PackAssert.ThrowsAsync<ObjectDisposedException>(() => ((IWorkspaceHashes)w).HashAsync("empty", token), "disposed").ConfigureAwait(false);
        }
    }
}

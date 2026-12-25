namespace Test.Shared.Packs
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Subjects;
    using Waffle.Workspaces;

    /// <summary>
    /// Workspaces: path escapes, links, commands, limits, process cleanup and snapshots.
    /// </summary>
    public static class WorkspaceTests
    {
        private const string _Suite = "Workspaces";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            string? shell = PackBuilder.NeedsShell;
            string? links = OperatingSystem.IsWindows() ? "links need extra rights on Windows" : null;
            return new TestSuiteDescriptor(_Suite, "Workspaces", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Paths", "Absolute, parent, blank and control character paths are refused; the rest is normalized", PathsAsync),
                new TestCaseDescriptor(_Suite, "ReadWriteDelete", "Files are written byte exact, replaced, read and deleted", FilesAsync),
                new TestCaseDescriptor(_Suite, "FileLimits", "File size limits and folder clashes are reported", FileLimitsAsync),
                new TestCaseDescriptor(_Suite, "LinksOut", "Links that leave the workspace are refused for read, write, delete and commands", LinksOutAsync, null, links),
                new TestCaseDescriptor(_Suite, "LinksIn", "Links that stay inside work; loops and links to nothing are refused", LinksInAsync, null, links),
                new TestCaseDescriptor(_Suite, "SnapshotLinks", "A snapshot records links without following them", SnapshotLinksAsync, null, links),
                new TestCaseDescriptor(_Suite, "DisposeKeepsTargets", "Deleting a workspace leaves what its links point to", DisposeLinksAsync, null, links),
                new TestCaseDescriptor(_Suite, "NoShell", "Arguments reach the program unchanged; nothing expands them", NoShellAsync, null, shell),
                new TestCaseDescriptor(_Suite, "ExitAndStreams", "Exit code, output, error output and folder", StreamsAsync, null, shell),
                new TestCaseDescriptor(_Suite, "MissingProgram", "A program that does not exist is a result, not an exception", MissingAsync),
                new TestCaseDescriptor(_Suite, "OutputLimit", "Long output keeps its end and does not block the program", OutputAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Timeout", "A timeout stops the command and its children", TimeoutAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Cancel", "Cancellation stops the command and its children", CancelAsync, null, shell),
                new TestCaseDescriptor(_Suite, "BackgroundChild", "A child that holds the output open does not hang the caller", BackgroundAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Environment", "Secrets are not passed on; the command's own variables are", EnvironmentAsync, null, shell),
                new TestCaseDescriptor(_Suite, "Snapshots", "Changes list added, changed and removed files in order", SnapshotsAsync),
                new TestCaseDescriptor(_Suite, "Provider", "Workspaces are separate, deleted when disposed and kept on request", ProviderAsync),
                new TestCaseDescriptor(_Suite, "Setters", "Out of range settings throw", SettersAsync),
                new TestCaseDescriptor(_Suite, "EpisodeRequest", "The sandbox folder falls back to the workspace's folder", EpisodeAsync)
            });
        }

        private static async Task PathsAsync(CancellationToken token)
        {
            foreach (string bad in new string[] { "", " ", "/etc/passwd", "\\\\server\\share", "\\x", "C:\\x", "c:x", "..", "../x", "a/../../x", "a/..", "a\\..\\..\\x", "a/.. /x", "a/.../x", ".", "a\0b", "a\nb", new string('a', WorkspacePath.MaxLength + 1) })
            {
                CoreAssert.True(WorkspacePath.Problem(bad) != null, "refused: " + bad);
                CoreAssert.Throws<WorkspacePathException>(() => WorkspacePath.Normalize(bad), "normalize " + bad);
                IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
                await using (w.ConfigureAwait(false))
                {
                    await PackAssert.ThrowsAsync<WorkspacePathException>(() => w.ReadAsync(bad, token), "read " + bad).ConfigureAwait(false);
                    await PackAssert.ThrowsAsync<WorkspacePathException>(() => w.WriteAsync(bad, new byte[1], token), "write " + bad).ConfigureAwait(false);
                    await PackAssert.ThrowsAsync<WorkspacePathException>(() => w.DeleteAsync(bad, token), "delete " + bad).ConfigureAwait(false);
                }
            }
            CoreAssert.Equal("a/b.txt", WorkspacePath.Normalize("./a//b.txt"), "dots and double slashes");
            CoreAssert.Equal("a/b.txt", WorkspacePath.Normalize("a\\b.txt"), "backslash");
            CoreAssert.Equal("a/..b", WorkspacePath.Normalize("a/..b"), "a name that starts with dots");
            CoreAssert.Equal(new string('a', WorkspacePath.MaxLength), WorkspacePath.Normalize(new string('a', WorkspacePath.MaxLength)), "longest path");
        }

        private static async Task FilesAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                byte[] bytes = new byte[] { 0xEF, 0xBB, 0xBF, (byte)'a', 13, 10, 0, 255 };
                await w.WriteAsync("deep/er/x.bin", bytes, token).ConfigureAwait(false);
                CoreAssert.Equal(Convert.ToHexString(bytes), Convert.ToHexString((await w.ReadAsync("deep/er/x.bin", token).ConfigureAwait(false))!), "bytes are exact");
                await w.WriteAsync("deep/er/x.bin", Array.Empty<byte>(), token).ConfigureAwait(false);
                CoreAssert.Equal(0, (await w.ReadAsync("deep/er/x.bin", token).ConfigureAwait(false))!.Length, "empty file");
                CoreAssert.Equal(1, Directory.GetFileSystemEntries(Path.Combine(w.LocalPath!, "deep", "er")).Length, "no temporary file is left");
                await w.DeleteAsync("deep/er/x.bin", token).ConfigureAwait(false);
                CoreAssert.True(await w.ReadAsync("deep/er/x.bin", token).ConfigureAwait(false) == null, "deleted");
                await w.DeleteAsync("deep/er/x.bin", token).ConfigureAwait(false);
                CoreAssert.True(await w.ReadAsync("no/such/folder", token).ConfigureAwait(false) == null, "missing");
                await PackAssert.ThrowsAsync<ArgumentNullException>(() => w.WriteAsync("x", null!, token), "null content").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<ArgumentNullException>(() => w.RunAsync(null!, token), "null command").ConfigureAwait(false);
                using (CancellationTokenSource canceled = new CancellationTokenSource())
                {
                    await canceled.CancelAsync().ConfigureAwait(false);
                    await PackAssert.ThrowsAsync<OperationCanceledException>(() => w.WriteAsync("late.txt", bytes, canceled.Token), "canceled write").ConfigureAwait(false);
                }
                CoreAssert.True(await w.ReadAsync("late.txt", token).ConfigureAwait(false) == null, "a canceled write leaves nothing");
            }
        }

        private static async Task FileLimitsAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                ((LocalWorkspace)w).MaxFileBytes = 4;
                await w.WriteAsync("four", new byte[4], token).ConfigureAwait(false);
                CoreAssert.Equal(4, (await w.ReadAsync("four", token).ConfigureAwait(false))!.Length, "at the limit");
                File.WriteAllBytes(Path.Combine(w.LocalPath!, "five"), new byte[5]);
                await PackAssert.ThrowsAsync<SandboxException>(() => w.ReadAsync("five", token), "above the limit").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<SandboxException>(() => w.WriteAsync("four/x", new byte[1], token), "a file as a folder").ConfigureAwait(false);
                Directory.CreateDirectory(Path.Combine(w.LocalPath!, "folder"));
                await PackAssert.ThrowsAsync<SandboxException>(() => w.WriteAsync("folder", new byte[1], token), "a folder as a file").ConfigureAwait(false);
            }
        }

        private static async Task LinksOutAsync(CancellationToken token)
        {
            IWorkspace outside = await PackAssert.NewAsync(token).ConfigureAwait(false);
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (outside.ConfigureAwait(false))
            await using (w.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(outside, "secret.txt", "secret").ConfigureAwait(false);
                await PackAssert.WriteAsync(outside, "tool.sh", "#!/bin/sh\necho ran > \"$0.ran\"\n").ConfigureAwait(false);
                string target = outside.LocalPath!;
                File.CreateSymbolicLink(Path.Combine(w.LocalPath!, "file"), Path.Combine(target, "secret.txt"));
                File.CreateSymbolicLink(Path.Combine(w.LocalPath!, "tool"), Path.Combine(target, "tool.sh"));
                Directory.CreateSymbolicLink(Path.Combine(w.LocalPath!, "folder"), target);
                Directory.CreateSymbolicLink(Path.Combine(w.LocalPath!, "relative"), "../" + Path.GetFileName(target));
                File.CreateSymbolicLink(Path.Combine(w.LocalPath!, "hop"), "folder/secret.txt");
                foreach (string path in new string[] { "file", "folder/secret.txt", "relative/secret.txt", "hop" })
                {
                    await PackAssert.ThrowsAsync<WorkspacePathException>(() => w.ReadAsync(path, token), "read " + path).ConfigureAwait(false);
                    await PackAssert.ThrowsAsync<WorkspacePathException>(() => PackAssert.WriteAsync(w, path, "changed"), "write " + path).ConfigureAwait(false);
                }
                await PackAssert.ThrowsAsync<WorkspacePathException>(() => PackAssert.WriteAsync(w, "folder/new.txt", "x"), "a new file behind a link").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<WorkspacePathException>(() => w.DeleteAsync("folder/secret.txt", token), "delete behind a link").ConfigureAwait(false);
                await PackAssert.ThrowsAsync<WorkspacePathException>(() => w.RunAsync(new WorkspaceCommand("./tool", Array.Empty<string>()), token), "run behind a link").ConfigureAwait(false);
                CoreAssert.Equal("secret", await PackAssert.ReadAsync(outside, "secret.txt").ConfigureAwait(false), "the outside file is untouched");
                CoreAssert.Equal(2, Directory.GetFileSystemEntries(target).Length, "nothing was created outside");
            }
        }

        private static async Task LinksInAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(w, "real/a.txt", "a").ConfigureAwait(false);
                Directory.CreateSymbolicLink(Path.Combine(w.LocalPath!, "alias"), "real");
                CoreAssert.Equal("a", await PackAssert.ReadAsync(w, "alias/a.txt").ConfigureAwait(false), "read through an inner link");
                File.CreateSymbolicLink(Path.Combine(w.LocalPath!, "one"), "two");
                File.CreateSymbolicLink(Path.Combine(w.LocalPath!, "two"), "one");
                await PackAssert.ThrowsAsync<SandboxException>(() => w.ReadAsync("one", token), "a loop").ConfigureAwait(false);
                File.CreateSymbolicLink(Path.Combine(w.LocalPath!, "dangling"), "/nowhere/at/all");
                await PackAssert.ThrowsAsync<SandboxException>(() => PackAssert.WriteAsync(w, "dangling", "x"), "write through a link to nothing").ConfigureAwait(false);
            }
        }

        private static async Task SnapshotLinksAsync(CancellationToken token)
        {
            IWorkspace outside = await PackAssert.NewAsync(token).ConfigureAwait(false);
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (outside.ConfigureAwait(false))
            await using (w.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(outside, "secret.txt", "secret").ConfigureAwait(false);
                WorkspaceSnapshot before = await w.SnapshotAsync(token).ConfigureAwait(false);
                Directory.CreateSymbolicLink(Path.Combine(w.LocalPath!, "out"), outside.LocalPath!);
                Directory.CreateSymbolicLink(Path.Combine(w.LocalPath!, "self"), ".");
                WorkspaceSnapshot after = await w.SnapshotAsync(token).ConfigureAwait(false);
                List<WorkspaceChange> changes = before.ChangesTo(after);
                CoreAssert.Equal("out,self", String.Join(",", changes.Select(c => c.Path)), "only the links are listed");
                CoreAssert.Equal(outside.LocalPath, changes[0].After!.LinkTarget, "target");
            }
        }

        private static async Task DisposeLinksAsync(CancellationToken token)
        {
            IWorkspace outside = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (outside.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(outside, "keep/me.txt", "x").ConfigureAwait(false);
                IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
                Directory.CreateSymbolicLink(Path.Combine(w.LocalPath!, "out"), outside.LocalPath!);
                await PackAssert.WriteAsync(w, "locked/file.txt", "x").ConfigureAwait(false);
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(Path.Combine(w.LocalPath!, "locked"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
                await w.DisposeAsync().ConfigureAwait(false);
                await w.DisposeAsync().ConfigureAwait(false);
                CoreAssert.True(!Directory.Exists(w.LocalPath), "the workspace is gone, read-only folders included");
                CoreAssert.Equal("x", await PackAssert.ReadAsync(outside, "keep/me.txt").ConfigureAwait(false), "the link's target is still there");
            }
        }

        private static async Task NoShellAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                string[] arguments = new string[] { "%s|", "$HOME", "`id`", "a b", "*", "\"q\"", "'s'", "; touch pwned", "&&", "", "\u00e9" };
                WorkspaceCommandResult r = await w.RunAsync(new WorkspaceCommand("printf", arguments), token).ConfigureAwait(false);
                CoreAssert.Equal(String.Join("|", arguments.Skip(1)) + "|", r.StandardOutput, "arguments");
                CoreAssert.Equal(0, Directory.GetFileSystemEntries(w.LocalPath!).Length, "nothing was run");
            }
        }

        private static async Task StreamsAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(w, "here.txt", "in the workspace").ConfigureAwait(false);
                WorkspaceCommandResult r = await w.RunAsync(PackAssert.Sh("cat here.txt; echo oops >&2; read x; exit 7"), token).ConfigureAwait(false);
                CoreAssert.Equal("in the workspace", r.StandardOutput, "output");
                CoreAssert.Equal("oops", r.StandardError.Trim(), "error output");
                CoreAssert.Equal(7, r.ExitCode, "exit code; reading input ends at once");
                CoreAssert.True(!r.Success && r.Started && !r.TimedOut && !r.OutputTruncated, "flags");
            }
        }

        private static async Task MissingAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                foreach (string name in new string[] { "waffle-no-such-program", "tools/missing" })
                {
                    WorkspaceCommandResult r = await w.RunAsync(new WorkspaceCommand(name, Array.Empty<string>()), token).ConfigureAwait(false);
                    CoreAssert.True(!r.Started && !r.Success, name + " did not start");
                    PackAssert.Contains(r.StandardError, name, "message");
                }
                await PackAssert.ThrowsAsync<WorkspacePathException>(() => w.RunAsync(new WorkspaceCommand("../sh", Array.Empty<string>()), token), "program in a parent folder").ConfigureAwait(false);
            }
        }

        private static async Task OutputAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                WorkspaceCommand c = PackAssert.Sh("i=0; while [ $i -lt 20000 ]; do echo line$i; echo err$i >&2; i=$((i+1)); done; echo END");
                c.MaxOutputChars = 1000;
                WorkspaceCommandResult r = await w.RunAsync(c, token).ConfigureAwait(false);
                CoreAssert.True(r.Success && r.OutputTruncated, "finished and shortened");
                CoreAssert.True(r.StandardOutput.TrimEnd().EndsWith("END", StringComparison.Ordinal), "the end is kept");
                CoreAssert.True(r.StandardOutput.Length <= 1200 && r.StandardError.Length <= 1200, "limits: " + r.StandardOutput.Length + ", " + r.StandardError.Length);
            }
        }

        private static async Task<int> ChildAsync(IWorkspace w)
        {
            string path = Path.Combine(w.LocalPath!, "child.pid");
            await PackAssert.UntilAsync(() => File.Exists(path) && File.ReadAllText(path).EndsWith('\n'), "the child's process id").ConfigureAwait(false);
            return Int32.Parse(File.ReadAllText(path).Trim(), CultureInfo.InvariantCulture);
        }

        private static async Task TimeoutAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                WorkspaceCommand c = PackAssert.Sh("echo before; sleep 60 & echo $! > child.pid; wait");
                c.TimeoutSeconds = 1;
                Stopwatch watch = Stopwatch.StartNew();
                WorkspaceCommandResult r = await w.RunAsync(c, token).ConfigureAwait(false);
                CoreAssert.True(r.TimedOut && !r.Success && r.Started, "timed out");
                CoreAssert.True(watch.Elapsed < TimeSpan.FromSeconds(15), "returned in time");
                PackAssert.Contains(r.StandardOutput, "before", "output so far");
                int child = await ChildAsync(w).ConfigureAwait(false);
                await PackAssert.UntilAsync(() => !PackAssert.IsRunning(child), "the child to stop").ConfigureAwait(false);
            }
        }

        private static async Task CancelAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            using (CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task<WorkspaceCommandResult> run = w.RunAsync(PackAssert.Sh("(sleep 60 & echo $! > child.pid; wait) & wait"), stop.Token);
                int child = await ChildAsync(w).ConfigureAwait(false);
                CoreAssert.True(PackAssert.IsRunning(child), "the grandchild runs first");
                await stop.CancelAsync().ConfigureAwait(false);
                await PackAssert.ThrowsAsync<OperationCanceledException>(() => run, "canceled").ConfigureAwait(false);
                await PackAssert.UntilAsync(() => !PackAssert.IsRunning(child), "the grandchild to stop").ConfigureAwait(false);
            }
        }

        private static async Task BackgroundAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                Stopwatch watch = Stopwatch.StartNew();
                WorkspaceCommandResult r = await w.RunAsync(PackAssert.Sh("sleep 20 & echo $! > child.pid; echo done"), token).ConfigureAwait(false);
                int child = await ChildAsync(w).ConfigureAwait(false);
                try
                {
                    CoreAssert.True(r.Success, "the command itself ended");
                    CoreAssert.Equal("done", r.StandardOutput.Trim(), "output");
                    CoreAssert.True(watch.Elapsed < TimeSpan.FromSeconds(15), "did not wait for the child");
                }
                finally
                {
                    // Its parent has ended, so the workspace cannot know it. This test started it, so this test stops it.
                    try
                    {
                        using (Process p = Process.GetProcessById(child)) p.Kill();
                    }
                    catch (ArgumentException)
                    {
                    }
                }
            }
        }

        private static async Task EnvironmentAsync(CancellationToken token)
        {
            string name = "WAFFLE_TEST_SECRET_" + Guid.NewGuid().ToString("N");
            Environment.SetEnvironmentVariable(name, "hidden");
            try
            {
                IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
                await using (w.ConfigureAwait(false))
                {
                    WorkspaceCommand c = PackAssert.Sh("env");
                    c.Environment["PACK_VALUE"] = "a b";
                    WorkspaceCommandResult r = await w.RunAsync(c, token).ConfigureAwait(false);
                    CoreAssert.True(!r.StandardOutput.Contains(name, StringComparison.Ordinal), "the secret is not passed on");
                    PackAssert.Contains(r.StandardOutput, "PACK_VALUE=a b", "own variable");
                    PackAssert.Contains(r.StandardOutput, "PATH=", "path");
                }
                LocalWorkspaceProvider open = new LocalWorkspaceProvider { InheritEnvironment = true };
                w = await open.CreateAsync("open", token).ConfigureAwait(false);
                await using (w.ConfigureAwait(false)) PackAssert.Contains((await w.RunAsync(PackAssert.Sh("env"), token).ConfigureAwait(false)).StandardOutput, name + "=hidden", "passed on when asked");
            }
            finally
            {
                Environment.SetEnvironmentVariable(name, null);
            }
        }

        private static async Task SnapshotsAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                await PackAssert.WriteAsync(w, "same.txt", "s").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "z/changed.txt", "1").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "gone.txt", "g").ConfigureAwait(false);
                WorkspaceSnapshot before = await w.SnapshotAsync(token).ConfigureAwait(false);
                CoreAssert.Equal(0, before.ChangesTo(before).Count, "no change");
                await PackAssert.WriteAsync(w, "z/changed.txt", "2").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, "added.txt", "a").ConfigureAwait(false);
                await PackAssert.WriteAsync(w, ".git/config", "x").ConfigureAwait(false);
                await w.DeleteAsync("gone.txt", token).ConfigureAwait(false);
                List<WorkspaceChange> changes = before.ChangesTo(await w.SnapshotAsync(token).ConfigureAwait(false));
                CoreAssert.Equal("added.txt:Added,gone.txt:Deleted,z/changed.txt:Modified", String.Join(",", changes.Select(c => c.Path + ":" + c.Kind)), "changes; .git is left out");
                CoreAssert.Equal("1", Encoding.UTF8.GetString(changes[2].Before!.Content!), "content before");
                CoreAssert.Equal("2", Encoding.UTF8.GetString(changes[2].After!.Content!), "content after");
            }
        }

        private static async Task ProviderAsync(CancellationToken token)
        {
            IWorkspace root = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (root.ConfigureAwait(false))
            {
                LocalWorkspaceProvider p = new LocalWorkspaceProvider { RootDirectory = root.LocalPath };
                IWorkspace[] many = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => p.CreateAsync("../same: label/\u00e9", token))).ConfigureAwait(false);
                CoreAssert.Equal(20, many.Select(w => w.LocalPath).Distinct(StringComparer.Ordinal).Count(), "separate folders");
                CoreAssert.True(many.All(w => Path.GetDirectoryName(w.LocalPath) == root.LocalPath), "a label cannot move the folder");
                foreach (IWorkspace w in many) await w.DisposeAsync().ConfigureAwait(false);
                CoreAssert.Equal(0, Directory.GetFileSystemEntries(root.LocalPath!).Length, "all deleted");
                p.Keep = true;
                IWorkspace kept = await p.CreateAsync("kept", token).ConfigureAwait(false);
                await kept.DisposeAsync().ConfigureAwait(false);
                CoreAssert.True(Directory.Exists(kept.LocalPath), "kept");
                await PackAssert.ThrowsAsync<ObjectDisposedException>(() => kept.ReadAsync("x", token), "use after dispose").ConfigureAwait(false);
            }
        }

        private static Task SettersAsync(CancellationToken token)
        {
            WorkspaceCommand c = new WorkspaceCommand("x", Array.Empty<string>());
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => c.TimeoutSeconds = 0, "timeout 0");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => c.TimeoutSeconds = 86401, "timeout above");
            c.TimeoutSeconds = 86400;
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => c.MaxOutputChars = 255, "output below");
            CoreAssert.Throws<ArgumentOutOfRangeException>(() => c.MaxOutputChars = 16777217, "output above");
            CoreAssert.Throws<ArgumentNullException>(() => c.Environment = null!, "null environment");
            CoreAssert.Throws<ArgumentException>(() => new WorkspaceCommand(" ", Array.Empty<string>()), "blank program");
            CoreAssert.Equal(0, new WorkspaceCommand("x").Arguments.Count, "no arguments");
            CoreAssert.Throws<ArgumentException>(() => new WorkspaceCommand("x", new string[] { null! }), "null argument");
            CoreAssert.Throws<ArgumentException>(() => new LocalWorkspace(" "), "blank folder");
            CoreAssert.Throws<ArgumentException>(() => new LocalWorkspaceProvider().RootDirectory = " ", "blank root");
            WorkspaceCommandResult r = new WorkspaceCommandResult { DurationMs = -5, StandardOutput = null! };
            CoreAssert.Equal(0L, r.DurationMs, "a measurement is clamped");
            CoreAssert.Equal("", r.StandardOutput, "missing output is empty");
            return Task.CompletedTask;
        }

        private static async Task EpisodeAsync(CancellationToken token)
        {
            IWorkspace w = await PackAssert.NewAsync(token).ConfigureAwait(false);
            await using (w.ConfigureAwait(false))
            {
                EpisodeRequest r = new EpisodeRequest();
                CoreAssert.Equal("", r.SandboxDirectory, "default");
                r.Workspace = w;
                CoreAssert.Equal(w.LocalPath, r.SandboxDirectory, "from the workspace");
                r.SandboxDirectory = "/somewhere";
                CoreAssert.Equal("/somewhere", r.SandboxDirectory, "set directly");
                r.Workspace = null;
                CoreAssert.Equal("/somewhere", r.SandboxDirectory, "without a workspace, as before");
            }
        }
    }
}

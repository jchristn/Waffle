namespace Test.Shared.Subjects
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Subjects.Harness;

    /// <summary>
    /// Links that an agent creates in its sandbox never lead Waffle outside it.
    /// </summary>
    public static class SandboxLinkTests
    {
        private const string _Suite = "Sandbox-Links";
        private const string _Secret = "outside-secret";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Links in the harness sandbox", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "SnapshotOutside", "Links to outside files and folders are not read", ct => WithSandbox(SnapshotOutside)),
                new TestCaseDescriptor(_Suite, "SnapshotInside", "Links to files inside the sandbox read as those files", ct => WithSandbox(SnapshotInside)),
                new TestCaseDescriptor(_Suite, "SnapshotBroken", "Broken links and loops are ignored", ct => WithSandbox(SnapshotBroken)),
                new TestCaseDescriptor(_Suite, "ProtectOutside", "Protecting a folder leaves linked outside files alone", ct => WithSandbox(ProtectOutside)),
                new TestCaseDescriptor(_Suite, "CommandLog", "A command log replaced by a link is not read", ct => WithSandbox(CommandLog)),
                new TestCaseDescriptor(_Suite, "Cleanup", "Cleanup changes and deletes nothing outside", ct => Cleanup())
            });
        }

        private static Task WithSandbox(Action<Sandbox, string> test)
        {
            // Creating links needs a special right on Windows.
            if (OperatingSystem.IsWindows()) return Task.CompletedTask;
            string outside = Directory.CreateTempSubdirectory("waffle-outside-").FullName;
            try
            {
                Directory.CreateDirectory(Path.Combine(outside, "sub"));
                File.WriteAllText(Path.Combine(outside, "secret.txt"), _Secret);
                File.WriteAllText(Path.Combine(outside, "sub", "deep.txt"), _Secret);
                using (Sandbox s = Sandbox.Create(null))
                {
                    s.WriteFiles(new Dictionary<string, string> { { "a/real.txt", "inside" } });
                    test(s, outside);
                }
                CoreAssert.Equal(_Secret, File.ReadAllText(Path.Combine(outside, "sub", "deep.txt")), "outside file after cleanup");
                CoreAssert.Equal(_Secret, File.ReadAllText(Path.Combine(outside, "secret.txt")), "outside file after cleanup");
            }
            finally
            {
                Directory.Delete(outside, true);
            }
            return Task.CompletedTask;
        }

        private static void SnapshotOutside(Sandbox s, string outside)
        {
            Directory.CreateSymbolicLink(Path.Combine(s.Directory, "folder"), outside);
            Directory.CreateSymbolicLink(Path.Combine(s.Directory, "a", "nested"), Path.Combine(outside, "sub"));
            File.CreateSymbolicLink(Path.Combine(s.Directory, "file.txt"), Path.Combine(outside, "secret.txt"));
            File.CreateSymbolicLink(Path.Combine(s.Directory, "hop1"), Path.Combine(s.Directory, "hop2"));
            File.CreateSymbolicLink(Path.Combine(s.Directory, "hop2"), Path.Combine(outside, "secret.txt"));
            File.CreateSymbolicLink(Path.Combine(s.Directory, "through"), Path.Combine(s.Directory, "folder", "secret.txt"));
            Expect(s, "a/real.txt=inside");
        }

        private static void SnapshotInside(Sandbox s, string outside)
        {
            File.CreateSymbolicLink(Path.Combine(s.Directory, "relative"), Path.Combine("a", "real.txt"));
            File.CreateSymbolicLink(Path.Combine(s.Directory, "a", "absolute"), Path.Combine(s.Directory, "a", "real.txt"));
            Expect(s, "a/absolute=inside;a/real.txt=inside;relative=inside");
        }

        private static void SnapshotBroken(Sandbox s, string outside)
        {
            File.CreateSymbolicLink(Path.Combine(s.Directory, "gone"), Path.Combine(s.Directory, "missing"));
            File.CreateSymbolicLink(Path.Combine(s.Directory, "x"), Path.Combine(s.Directory, "y"));
            File.CreateSymbolicLink(Path.Combine(s.Directory, "y"), Path.Combine(s.Directory, "x"));
            Directory.CreateSymbolicLink(Path.Combine(s.Directory, "a", "loop"), s.Directory);
            Expect(s, "a/real.txt=inside");
        }

        private static void ProtectOutside(Sandbox s, string outside)
        {
            if (OperatingSystem.IsWindows()) return;
            Directory.CreateSymbolicLink(Path.Combine(s.Directory, "a", "folder"), outside);
            File.CreateSymbolicLink(Path.Combine(s.Directory, "a", "file"), Path.Combine(outside, "secret.txt"));
            UnixFileMode file = File.GetUnixFileMode(Path.Combine(outside, "secret.txt"));
            UnixFileMode folder = File.GetUnixFileMode(Path.Combine(outside, "sub"));
            s.ProtectFiles(new List<string> { "a" });
            CoreAssert.Equal(file, File.GetUnixFileMode(Path.Combine(outside, "secret.txt")), "outside file mode");
            CoreAssert.Equal(folder, File.GetUnixFileMode(Path.Combine(outside, "sub")), "outside folder mode");
            CoreAssert.True((File.GetUnixFileMode(Path.Combine(s.Directory, "a", "real.txt")) & UnixFileMode.UserWrite) == 0, "the inside file was not protected");
        }

        private static void CommandLog(Sandbox s, string outside)
        {
            File.WriteAllText(s.CommandLogPath, "run_tests\n");
            CoreAssert.Equal(1, s.ReadCommandLog().Count, "real log");
            File.Delete(s.CommandLogPath);
            File.CreateSymbolicLink(s.CommandLogPath, Path.Combine(outside, "secret.txt"));
            CoreAssert.Equal(0, s.ReadCommandLog().Count, "linked log");
        }

        private static Task Cleanup()
        {
            if (OperatingSystem.IsWindows()) return Task.CompletedTask;
            UnixFileMode closed = UnixFileMode.UserRead | UnixFileMode.UserExecute;
            string outside = Directory.CreateTempSubdirectory("waffle-outside-").FullName;
            string locked = Path.Combine(outside, "locked");
            Directory.CreateDirectory(locked);
            try
            {
                File.WriteAllText(Path.Combine(locked, "keep.txt"), _Secret);
                File.SetUnixFileMode(locked, closed);
                Sandbox s = Sandbox.Create(null);
                Directory.CreateSymbolicLink(Path.Combine(s.Directory, "folder"), outside);
                s.Dispose();
                CoreAssert.True(!Directory.Exists(s.Directory), "the sandbox was not deleted");
                CoreAssert.Equal(closed, File.GetUnixFileMode(locked), "mode of an outside folder");
                CoreAssert.True(File.Exists(Path.Combine(locked, "keep.txt")), "an outside file was deleted");
            }
            finally
            {
                File.SetUnixFileMode(locked, closed | UnixFileMode.UserWrite);
                Directory.Delete(outside, true);
            }
            return Task.CompletedTask;
        }

        private static void Expect(Sandbox s, string expected)
        {
            List<string> found = new List<string>();
            foreach (KeyValuePair<string, string> f in s.Snapshot()) found.Add(f.Key + "=" + f.Value);
            found.Sort(StringComparer.Ordinal);
            CoreAssert.Equal(expected, String.Join(";", found), "files read");
        }
    }
}

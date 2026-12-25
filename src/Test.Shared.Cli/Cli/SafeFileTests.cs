namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.Telemetry;
    using Touchstone.Core;
    using Waffle.Cli.Commands;

    /// <summary>
    /// Files of the user are replaced in one step.
    /// </summary>
    public static class SafeFileTests
    {
        private const string _Suite = "Cli-SafeFile";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.SafeFile", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Whole", "A reader sees the old content or the new one, never a part", WholeAsync),
                new TestCaseDescriptor(_Suite, "Keeps", "Permissions and symbolic links stay, and nothing is left behind", KeepsAsync),
                new TestCaseDescriptor(_Suite, "Refused", "What cannot be written leaves the old file", RefusedAsync)
            });
        }

        private static Task WholeAsync(CancellationToken token)
        {
            return TelemetryAssert.InFolderAsync(async folder =>
            {
                string path = Path.Combine(folder, "a.json");
                string[] texts = new string[] { new string('a', 300000), new string('b', 200000) };
                SafeFile.WriteText(path, texts[0]);
                using CancellationTokenSource done = CancellationTokenSource.CreateLinkedTokenSource(token);
                Task<int> reader = Task.Run(() =>
                {
                    int reads = 0;
                    while (!done.IsCancellationRequested)
                    {
                        string seen = File.ReadAllText(path);
                        CoreAssert.True(texts.Contains(seen), "a part was read: " + seen.Length + " characters");
                        reads++;
                    }
                    return reads;
                }, CancellationToken.None);
                // Windows does not replace a file while another program reads it.
                for (int i = 1; i <= (OperatingSystem.IsWindows() ? 0 : 200); i++) SafeFile.WriteText(path, texts[i % 2]);
                await Task.Delay(20, token).ConfigureAwait(false);
                await done.CancelAsync().ConfigureAwait(false);
                CoreAssert.True(await reader.ConfigureAwait(false) > 0, "nothing was read");
                CoreAssert.Equal(1, Directory.GetFiles(folder).Length, "files left behind");
            });
        }

        private static Task KeepsAsync(CancellationToken token)
        {
            return TelemetryAssert.InFolderAsync(folder =>
            {
                string path = Path.Combine(folder, "a.json");
                SafeFile.WriteText(path, "one é");
                CoreAssert.Equal("6F6E6520C3A9", Convert.ToHexString(File.ReadAllBytes(path)), "UTF-8 without a mark");
                if (OperatingSystem.IsWindows()) return Task.CompletedTask;
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                string link = Path.Combine(folder, "link.json");
                File.CreateSymbolicLink(link, "a.json");
                SafeFile.WriteText(link, "two");
                CoreAssert.Equal("a.json two", new FileInfo(link).LinkTarget + " " + File.ReadAllText(path), "the link stays and its target changes");
                CoreAssert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path), "permissions");
                CoreAssert.Equal(2, Directory.GetFileSystemEntries(folder).Length, "files left behind");
                return Task.CompletedTask;
            });
        }

        private static Task RefusedAsync(CancellationToken token)
        {
            return TelemetryAssert.InFolderAsync(folder =>
            {
                string path = Path.Combine(folder, "a.json");
                SafeFile.WriteText(path, "old");
                File.SetAttributes(path, FileAttributes.ReadOnly);
                CoreAssert.Throws<UnauthorizedAccessException>(() => SafeFile.WriteText(path, "new"), "read-only");
                CoreAssert.Equal("old 1", File.ReadAllText(path) + " " + Directory.GetFiles(folder).Length, "the old file");
                File.SetAttributes(path, FileAttributes.Normal);
                CoreAssert.Throws<DirectoryNotFoundException>(() => SafeFile.WriteText(Path.Combine(folder, "none", "a.json"), "new"), "no folder");
                CoreAssert.Throws<ArgumentNullException>(() => SafeFile.WriteText(null!, "x"), "null path");
                CoreAssert.Throws<ArgumentException>(() => SafeFile.WriteText(" ", "x"), "blank path");
                CoreAssert.Throws<ArgumentNullException>(() => SafeFile.WriteText(path, null!), "null text");
                return Task.CompletedTask;
            });
        }
    }
}

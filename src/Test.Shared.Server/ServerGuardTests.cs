namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Server;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Jobs;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Settings;

    /// <summary>
    /// Properties and parameters of the server: null, values beyond the limits, and the limits themselves.
    /// </summary>
    public static class ServerGuardTests
    {
        private const string _Suite = "ServerGuards";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Checks of properties and parameters of the server", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "NullProperties", "No property that must not be null accepts null", NullPropertiesAsync),
                new TestCaseDescriptor(_Suite, "NullParameters", "No public method accepts null where it is not allowed", NullParametersAsync),
                new TestCaseDescriptor(_Suite, "Numbers", "Numbers take their limits, and what is beyond is refused or clamped", NumbersAsync)
            });
        }

        private static Task NullPropertiesAsync(CancellationToken token)
        {
            int core;
            int server;
            List<string> bad = NullSweep.Properties(typeof(Require).Assembly, out core);
            bad.AddRange(NullSweep.Properties(typeof(WaffleServer).Assembly, out server));
            CoreAssert.True(bad.Count < 1 && core > 200, bad.Count + " of " + core + " and " + server + ": " + String.Join("\n", bad));
            return Task.CompletedTask;
        }

        private static Task NullParametersAsync(CancellationToken token)
        {
            int core;
            int server;
            List<string> bad = NullSweep.Parameters(typeof(Require).Assembly, m => m.DeclaringType == typeof(Require), out core);
            bad.AddRange(NullSweep.Parameters(typeof(WaffleServer).Assembly, m => m.Name == "Main", out server));
            CoreAssert.True(bad.Count < 1 && core > 300 && server > 50, bad.Count + " of " + core + " and " + server + ": " + String.Join("\n", bad));
            return Task.CompletedTask;
        }

        private static Task NumbersAsync(CancellationToken token)
        {
            foreach (int limit in new int[] { 0, 3650 }) CoreAssert.Equal(limit, new RetentionSettings { PausedRunDays = limit }.PausedRunDays, "paused run days");
            foreach (int wrong in new int[] { -1, 3651 }) Throws("paused run days " + wrong, () => new RetentionSettings { PausedRunDays = wrong });
            List<UploadFile> none = new List<UploadFile> { new UploadFile { Path = "a.txt", Content = "a" } };
            foreach (long wrong in new long[] { 0, -1 })
            {
                Throws("upload limit " + wrong, () => FileSet.FromUpload(none, wrong));
                Throws("zip limit " + wrong, () => FileSet.FromZip(Array.Empty<byte>(), wrong));
            }
            CoreAssert.Equal(1L, FileSet.FromUpload(none, 1).SizeBytes, "exactly the limit");
            CoreAssert.Equal(1L, FileSet.FromUpload(none, Int64.MaxValue).SizeBytes, "the largest limit");
            JobContext context = new JobContext(new Job { Kind = "k" });
            context.Progress(-1, -1);
            CoreAssert.True(context.Job.ProgressDone == 0 && context.Job.ProgressTotal == 0, "progress below 0");
            context.Progress(0, null);
            CoreAssert.True(context.Job.ProgressTotal == null, "an unknown total");
            context.Progress(Int64.MaxValue, Int64.MaxValue);
            CoreAssert.True(context.Job.ProgressTotal == Int64.MaxValue, "the largest total");
            return Task.CompletedTask;
        }

        private static void Throws(string what, Action bad)
        {
            try
            {
                bad();
            }
            catch (ArgumentException)
            {
                return;
            }
            throw new InvalidOperationException(what + " was accepted");
        }
    }
}

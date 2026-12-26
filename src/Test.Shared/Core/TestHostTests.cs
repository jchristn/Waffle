namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Cli;
    using Touchstone.Core;

    /// <summary>
    /// The test programs fail when a run proves nothing.
    /// </summary>
    public static class TestHostTests
    {
        private const string _Suite = "TestHost";
        private const string _Reason = "no database here";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Test programs", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Plain", "A run passes, fails and is canceled like Touchstone says", PlainAsync),
                new TestCaseDescriptor(_Suite, "NothingRan", "A run without a test that ran fails", NothingRanAsync),
                new TestCaseDescriptor(_Suite, "Names", "Names that do not exist are refused before anything runs", NamesAsync),
                new TestCaseDescriptor(_Suite, "Shards", "Shards share the suites, may be empty and need a valid value", ShardsAsync),
                new TestCaseDescriptor(_Suite, "PostgresSkipped", "Skipped PostgreSQL tests pass by default and fail when they are required", PostgresSkippedAsync),
                new TestCaseDescriptor(_Suite, "PostgresPresent", "PostgreSQL tests that can run satisfy the requirement", PostgresPresentAsync),
                new TestCaseDescriptor(_Suite, "PostgresAbsent", "A program without PostgreSQL tests cannot satisfy the requirement", PostgresAbsentAsync),
                new TestCaseDescriptor(_Suite, "PostgresValues", "The variable takes 1, true, 0 and false only", PostgresValuesAsync),
                new TestCaseDescriptor(_Suite, "Null", "Null is refused", NullAsync)
            });
        }

        private static TestSuiteDescriptor Make(string id, Func<CancellationToken, Task> body, string? skip = null)
        {
            return new TestSuiteDescriptor(id, id, new List<TestCaseDescriptor> { new TestCaseDescriptor(id, "One", "one", body, null, skip) });
        }

        private static Task Pass(CancellationToken ct)
        {
            return Task.CompletedTask;
        }

        private static Task Fail(CancellationToken ct)
        {
            throw new InvalidOperationException("broken");
        }

        private static async Task ExpectAsync(int code, string text, IReadOnlyList<TestSuiteDescriptor> suites, string? required, CancellationToken ct, params string[] args)
        {
            StringWriter output = new StringWriter();
            StringWriter error = new StringWriter();
            int actual = await TestHost.RunAsync(suites, args, n => n == TestHost.RequirePostgresVariable ? required : null, output, error, ct).ConfigureAwait(false);
            string what = "[" + String.Join(" ", args) + "], required " + (required ?? "null") + ": " + output + error;
            CoreAssert.Equal(code, actual, what);
            CoreAssert.True((output + "\n" + error).Contains(text, StringComparison.Ordinal), "'" + text + "' is missing in " + what);
        }

        private static async Task PlainAsync(CancellationToken ct)
        {
            await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", new List<TestSuiteDescriptor> { Make("A", Pass) }, null, ct).ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, "broken", new List<TestSuiteDescriptor> { Make("A", Pass), Make("B", Fail) }, null, ct).ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitSuccess, "--suite", new List<TestSuiteDescriptor> { Make("A", Fail) }, null, ct, "--help").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "--wrong", new List<TestSuiteDescriptor> { Make("A", Pass) }, null, ct, "--wrong").ConfigureAwait(false);
            using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stop.Cancel();
            await ExpectAsync(ConsoleRunner.ExitCanceled, "", new List<TestSuiteDescriptor> { Make("A", Pass) }, null, stop.Token).ConfigureAwait(false);
        }

        private static async Task NothingRanAsync(CancellationToken ct)
        {
            List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor> { Make("A", Pass), Make("B", Pass, _Reason) };
            await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", suites, null, ct).ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, "No test ran.", suites, null, ct, "--suite", "B").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, "No test ran.", suites, null, ct, "--tag", "nobody-has-this").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, "No test ran.", suites, null, ct, "--suite", "B", "--skip", "omit").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, "No test ran.", new List<TestSuiteDescriptor>(), null, ct).ConfigureAwait(false);
        }

        private static async Task NamesAsync(CancellationToken ct)
        {
            List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor> { Make("A", Fail), Make("B", Pass) };
            await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", suites, null, ct, "--suite", "B").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", suites, null, ct, "--test", "B.One").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "No such suite or test: C", suites, null, ct, "--suite", "C").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "No such suite or test: b", suites, null, ct, "--suite", "b").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "No such suite or test: C", suites, null, ct, "--suite", "B, C").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "No such suite or test: B.Two", suites, null, ct, "--test", "B.Two").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "--suite", suites, null, ct, "--suite").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "No such suite or test: C", suites, null, ct, "--shard", "1/2", "--suite", "C").ConfigureAwait(false);
        }

        private static async Task ShardsAsync(CancellationToken ct)
        {
            List<string> ran = new List<string>();
            List<TestSuiteDescriptor> suites = new List<string> { "A", "B", "C" }.Select(id => Make(id, token =>
            {
                ran.Add(id);
                return Task.CompletedTask;
            })).ToList();
            await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", suites, null, ct, "--shard", "1/2").ConfigureAwait(false);
            CoreAssert.Equal("A,C", String.Join(",", ran), "first shard");
            await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", suites, null, ct, "--shard", "2/2").ConfigureAwait(false);
            CoreAssert.Equal("A,C,B", String.Join(",", ran), "both shards");
            await ExpectAsync(ConsoleRunner.ExitSuccess, "", suites, null, ct, "--shard", "2/2", "--suite", "A").ConfigureAwait(false);
            CoreAssert.Equal(3, ran.Count, "an empty shard runs nothing");
            foreach (string bad in new string[] { "0/2", "3/2", "1", "a/b", "1/2/3", "-1/2", "" }) await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "--shard needs a value", suites, null, ct, "--shard", bad).ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "--shard needs a value", suites, null, ct, "--shard").ConfigureAwait(false);
            CoreAssert.Equal(3, ran.Count, "a bad value runs nothing");
        }

        private static async Task PostgresSkippedAsync(CancellationToken ct)
        {
            List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor> { Make("ServerRunSqlite", Pass), Make("ServerRunPostgresql", Pass, _Reason), Make("ServerPagePostgresql", Pass) };
            foreach (string? off in new string?[] { null, "", "0" }) await ExpectAsync(ConsoleRunner.ExitSuccess, "Skipped: 1", suites, off, ct).ConfigureAwait(false);
            string message = "1 of 2 PostgreSQL tests would be skipped: " + _Reason + ". The first is ServerRunPostgresql.One.";
            await ExpectAsync(ConsoleRunner.ExitFailure, message, suites, "1", ct).ConfigureAwait(false);
            // Neither a filter, a shard nor hiding the skipped cases gets around it.
            await ExpectAsync(ConsoleRunner.ExitFailure, message, suites, "1", ct, "--skip", "omit").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, message, suites, "1", ct, "--suite", "ServerRunSqlite").ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, message, suites, "1", ct, "--shard", "1/3").ConfigureAwait(false);
        }

        private static async Task PostgresPresentAsync(CancellationToken ct)
        {
            // Another skipped test does not matter.
            List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor> { Make("Screenshots", Pass, "not asked for"), Make("ServerRunPostgresql", Pass) };
            await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", suites, "1", ct).ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, "broken", new List<TestSuiteDescriptor> { Make("ServerRunPostgresql", Fail) }, "1", ct).ConfigureAwait(false);
        }

        private static async Task PostgresAbsentAsync(CancellationToken ct)
        {
            await ExpectAsync(ConsoleRunner.ExitFailure, "no PostgreSQL tests", new List<TestSuiteDescriptor> { Make("ServerRunSqlite", Pass) }, "1", ct).ConfigureAwait(false);
            await ExpectAsync(ConsoleRunner.ExitFailure, "no PostgreSQL tests", new List<TestSuiteDescriptor>(), "true", ct).ConfigureAwait(false);
        }

        private static async Task PostgresValuesAsync(CancellationToken ct)
        {
            List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor> { Make("Other", Pass), Make("ServerRunPostgresql", Pass, _Reason) };
            foreach (string on in new string[] { "1", "true", "TRUE", " 1 " }) await ExpectAsync(ConsoleRunner.ExitFailure, _Reason, suites, on, ct).ConfigureAwait(false);
            foreach (string off in new string[] { "0", "false", "False", " " }) await ExpectAsync(ConsoleRunner.ExitSuccess, "Passed", suites, off, ct).ConfigureAwait(false);
            foreach (string bad in new string[] { "yes", "2", "on" }) await ExpectAsync(ConsoleRunner.ExitInvalidArguments, "must be 1, true, 0 or false", suites, bad, ct).ConfigureAwait(false);
        }

        private static async Task NullAsync(CancellationToken ct)
        {
            List<TestSuiteDescriptor> suites = new List<TestSuiteDescriptor> { Make("A", Pass) };
            List<Func<Task>> calls = new List<Func<Task>>
            {
                () => TestHost.RunAsync(null!, Array.Empty<string>(), n => null, TextWriter.Null, TextWriter.Null, ct),
                () => TestHost.RunAsync(suites, null!, n => null, TextWriter.Null, TextWriter.Null, ct),
                () => TestHost.RunAsync(suites, Array.Empty<string>(), null!, TextWriter.Null, TextWriter.Null, ct),
                () => TestHost.RunAsync(suites, Array.Empty<string>(), n => null, null!, TextWriter.Null, ct),
                () => TestHost.RunAsync(suites, Array.Empty<string>(), n => null, TextWriter.Null, null!, ct)
            };
            foreach (Func<Task> call in calls)
            {
                bool refused = false;
                try { await call().ConfigureAwait(false); }
                catch (ArgumentNullException) { refused = true; }
                CoreAssert.True(refused, "null was accepted");
            }
        }
    }
}

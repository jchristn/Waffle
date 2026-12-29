namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Reporting;

    /// <summary>
    /// Cli.OwnCases: list, validate, run and replay with own cases and changes of built-in tests.
    /// </summary>
    public static class CliOwnCaseTests
    {
        private const string _Suite = "Cli-OwnCases";

        private const string _Own = "{ \"id\": \"mine\", \"prompt\": \"Say hi.\", \"reference\": \"ANSWER: hi\", \"graders\": [ { \"type\": \"exactAnswer\", \"checks\": [ { \"id\": \"w\", \"expected\": [ \"hi\" ] } ] } ] }";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Cli.OwnCases", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "List", "list cases says what is changed, own, off and left out", ListAsync),
                new TestCaseDescriptor(_Suite, "ListPlain", "list cases without changes has no notes", ListPlainAsync),
                new TestCaseDescriptor(_Suite, "Validate", "validate tests own cases and names the one that fails", ValidateAsync),
                new TestCaseDescriptor(_Suite, "Run", "run and replay use the changes of a folder", RunAsync),
                new TestCaseDescriptor(_Suite, "Off", "run refuses a test that is off by its name", OffAsync)
            });
        }

        private static string Test(string more, string id = "output.json.bare", string generator = "outputJsonBare")
        {
            return "{ \"id\": \"" + id + "\", \"subDimension\": \"output.json\", \"kind\": \"standard\", \"requires\": [ \"text\" ], \"generator\": \"" + generator + "\"" + more + " }";
        }

        private static async Task InFolderAsync(string tests, Func<string, Task> body)
        {
            string folder = Path.Combine(Path.GetTempPath(), "waffle-own-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(folder, "tests"));
            try
            {
                File.WriteAllText(Path.Combine(folder, "tests", "changes.json"), "{ \"changes\": 1, \"suite\": \"output\", \"baseVersion\": 3, \"templates\": [ " + tests + " ] }");
                await body(folder).ConfigureAwait(false);
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        private static string Row(CliRunResult r, string id)
        {
            return r.Stdout.Split('\n').Single(l => l.StartsWith(id + " ", StringComparison.Ordinal)).TrimEnd();
        }

        private static Task ListAsync(CancellationToken ct)
        {
            string off = _Own.Replace("\"id\": \"mine\",", "\"id\": \"idle\", \"enabled\": false,", StringComparison.Ordinal);
            return InFolderAsync(Test(", \"without\": [ \"v1\", \"v2\" ], \"cases\": [ " + _Own + ", " + off + " ]") + ", " + Test(", \"enabled\": false", "output.json.schema", "outputJsonSchema"), async folder =>
            {
                CliRunResult r = await CliHarness.RunAsync(new string[] { "list", "cases", "--dimensions", "output", "--suite-dir", Path.Combine(folder, "tests") }, null, ct).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
                CliHarness.Assert(Row(r, "output.json.bare").EndsWith("(changed, 2 own cases, 1 of them off, 2 left out)", StringComparison.Ordinal), Row(r, "output.json.bare"));
                CliHarness.Assert(Row(r, "output.json.schema").EndsWith("(off, changed)", StringComparison.Ordinal), Row(r, "output.json.schema"));
            });
        }

        private static async Task ListPlainAsync(CancellationToken ct)
        {
            CliRunResult r = await CliHarness.RunAsync(new string[] { "list", "cases" }, null, ct).ConfigureAwait(false);
            CliHarness.ExpectExit(r, 0);
            CliHarness.Assert(!r.Stdout.Contains('(', StringComparison.Ordinal), r.Stdout);
        }

        private static async Task ValidateAsync(CancellationToken ct)
        {
            await InFolderAsync(Test(", \"cases\": [ " + _Own + " ]"), async folder =>
            {
                CliRunResult r = await CliHarness.RunAsync(new string[] { "validate", "--suite-dir", Path.Combine(folder, "tests") }, null, ct).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 0);
            }).ConfigureAwait(false);
            await InFolderAsync(Test(", \"cases\": [ " + _Own.Replace("ANSWER: hi", "ANSWER: no", StringComparison.Ordinal) + " ]"), async folder =>
            {
                CliRunResult r = await CliHarness.RunAsync(new string[] { "validate", "--suite-dir", Path.Combine(folder, "tests") }, null, ct).ConfigureAwait(false);
                CliHarness.Assert(r.ExitCode != 0 && (r.Stdout + r.Stderr).Contains("output.json.bare/c-mine", StringComparison.Ordinal), r.ExitCode + " " + r.Stdout + r.Stderr);
            }).ConfigureAwait(false);
        }

        private static Task RunAsync(CancellationToken ct)
        {
            return InFolderAsync(Test(", \"casesOnly\": true, \"cases\": [ " + _Own + " ]"), async folder =>
            {
                string report = Path.Combine(folder, "r.json");
                CliRunResult r = await CliHarness.RunAsync(new string[] { "run", "--model", "m", "--dimensions", "output.json.bare", "--suite-dir", Path.Combine(folder, "tests"), "--transcripts", "all", "--output", report }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                CliHarness.Assert(File.Exists(report), r.ExitCode + " " + r.Stdout + r.Stderr);
                EvaluationReport made = JsonReportWriter.Deserialize(File.ReadAllText(report));
                CliHarness.Assert(made.Cases.Single().CaseId == "output.json.bare/c-mine" && made.Suites.Single(s => s.Id == "output").ChangedTests!.Single() == "output.json.bare", "the own case ran");
                string again = Path.Combine(folder, "again.json");
                r = await CliHarness.RunAsync(new string[] { "replay", report, "--output", again }, null, ct).ConfigureAwait(false);
                CliHarness.Assert(File.Exists(again), r.ExitCode + " " + r.Stdout + r.Stderr);
                CliHarness.Assert(!JsonReportWriter.Deserialize(File.ReadAllText(again)).Messages!.Any(m => m.Code == ReportMessageCodes.SuiteChangesMissing || m.Code == ReportMessageCodes.SuiteChanged), "replay finds the changes: " + r.Stderr);
            });
        }

        private static Task OffAsync(CancellationToken ct)
        {
            return InFolderAsync(Test(", \"enabled\": false"), async folder =>
            {
                CliRunResult r = await CliHarness.RunAsync(new string[] { "run", "--model", "m", "--dimensions", "output.json.bare", "--suite-dir", Path.Combine(folder, "tests") }, env => env.SubjectFactoryOverride = CliHarness.Echo(null, null), ct).ConfigureAwait(false);
                CliHarness.ExpectExit(r, 2);
                CliHarness.Assert(r.Stderr.Contains("turned off", StringComparison.Ordinal), r.Stderr);
            });
        }
    }
}

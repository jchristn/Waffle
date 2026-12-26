namespace Test.Shared.Server
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Runner.Protocol;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Models;
    using Waffle.Server.Core.Runs;

    /// <summary>
    /// The code lists of the contract and of the code are the same, and the server uses no code outside them.
    /// </summary>
    public static class CodeListTests
    {
        private const string _Suite = "ServerCodeLists";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Codes in the contract", new List<TestCaseDescriptor>
            {
                Case("Contract", "Every list has the same codes in the contract and in the code, each once", ContractAsync),
                Case("Audit", "Every audit event and kind of record in the source is listed, and every listed one is used", AuditAsync),
                Case("Health", "Every health status and check in the source is listed", HealthAsync),
                Case("Events", "Events and plan warnings take their code from the list", EventsAsync),
                Case("Messages", "Messages reject null and take over only sentences that are shown", MessagesAsync),
                Case("ErrorTexts", "The dashboard has a sentence for every error code of the server and of the runner protocol", ErrorTextsAsync)
            });
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(_Suite, id, name, body);
        }

        private static string Root()
        {
            return RepoPaths.FindRoot() ?? throw new InvalidOperationException("The repository was not found.");
        }

        private static async Task<Dictionary<string, string>> SourcesAsync(CancellationToken ct)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>();
            foreach (string project in new string[] { "Waffle.Server.Core", "Waffle.Server" })
            {
                foreach (string file in Directory.EnumerateFiles(Path.Combine(Root(), "src", project), "*.cs", SearchOption.AllDirectories))
                {
                    string inside = Path.GetRelativePath(Path.Combine(Root(), "src", project), file).Replace('\\', '/');
                    if (!inside.StartsWith("obj/", StringComparison.Ordinal) && !inside.StartsWith("bin/", StringComparison.Ordinal)) ret[project + "/" + inside] = await File.ReadAllTextAsync(file, ct).ConfigureAwait(false);
                }
            }
            CoreAssert.True(ret.Count > 100, "source files: " + ret.Count);
            return ret;
        }

        private static async Task ContractAsync(CancellationToken ct)
        {
            string text = (await File.ReadAllTextAsync(Path.Combine(Root(), "docs", "contracts", "rest-contracts.md"), ct).ConfigureAwait(false)).Replace("\r\n", "\n", StringComparison.Ordinal);
            string section = text.Split("\n## Code lists\n")[1].Split("\n## ")[0];
            Dictionary<string, string> documented = Regex.Matches(section, @"^\| `(\w+)` \| (?:open|closed) \| (.*) \|$", RegexOptions.Multiline).ToDictionary(m => m.Groups[1].Value, m => String.Join(" ", Regex.Matches(m.Groups[2].Value, "`([^`]+)`").Select(c => c.Groups[1].Value)));
            CoreAssert.Equal(String.Join(" ", CodeLists.All.Keys), String.Join(" ", documented.Keys), "lists");
            foreach (KeyValuePair<string, IReadOnlyList<string>> list in CodeLists.All)
            {
                CoreAssert.Equal(String.Join(" ", list.Value), documented[list.Key], list.Key);
                CoreAssert.Equal(list.Value.Count, list.Value.Distinct(StringComparer.Ordinal).Count(), list.Key + " has a code twice");
            }
            CoreAssert.Equal(RunMessageCodes.All.Count, RunMessageCodes.All.Distinct(StringComparer.Ordinal).Count(), "a code of a sentence has one meaning");
        }

        private static async Task AuditAsync(CancellationToken ct)
        {
            HashSet<string> types = new HashSet<string>();
            HashSet<string> resources = new HashSet<string>();
            foreach (KeyValuePair<string, string> file in await SourcesAsync(ct).ConfigureAwait(false))
            {
                foreach (Match m in Regex.Matches(file.Value, @"Audit\.RecordAsync\(\w+(?:\.\w+)*, ""(\w+)""(?:, ""(\w+)"")?"))
                {
                    types.Add(m.Groups[1].Value);
                    // The second text of a call without a caller is the outcome.
                    if (m.Groups[2].Success && m.Groups[2].Value != "failure" && m.Groups[2].Value != "success" && m.Groups[2].Value != "denied") resources.Add(m.Groups[2].Value);
                }
                foreach (Match m in Regex.Matches(file.Value, @"_Changes\.RecordAsync\(\w+, ""(\w+)"", ""(\w+)"""))
                {
                    types.Add(m.Groups[1].Value + Char.ToUpperInvariant(m.Groups[2].Value[0]) + m.Groups[2].Value.Substring(1));
                    resources.Add(m.Groups[1].Value);
                }
                foreach (Match m in Regex.Matches(file.Value, @"ChangedAsync\(caller, \w+(?:\.\w+)?, (?:pinned \? ""(\w+)"" : )?""(\w+)"""))
                    foreach (Group g in new Group[] { m.Groups[1], m.Groups[2] }) if (g.Success) types.Add(g.Value);
            }
            CoreAssert.Equal(Sorted(CodeLists.AuditEventTypes), Sorted(types), "event types");
            CoreAssert.Equal(Sorted(CodeLists.AuditResourceTypes), Sorted(resources), "resource types");
        }

        private static string Sorted(IEnumerable<string> values)
        {
            return String.Join(" ", values.OrderBy(v => v, StringComparer.Ordinal));
        }

        private static async Task HealthAsync(CancellationToken ct)
        {
            List<string> statuses = new List<string>();
            List<string> checks = new List<string>();
            foreach (KeyValuePair<string, string> file in await SourcesAsync(ct).ConfigureAwait(false))
            {
                if (!file.Value.Contains("HealthResponse", StringComparison.Ordinal)) continue;
                foreach (Match m in Regex.Matches(file.Value, @"\b_?Status = (?:.*\? ""(\w+)"" : )?""(\w+)"""))
                    foreach (Group g in new Group[] { m.Groups[1], m.Groups[2] }) if (g.Success) statuses.Add(g.Value);
                foreach (Match m in Regex.Matches(file.Value, @"Checks\[""(\w+)""\]")) checks.Add(m.Groups[1].Value);
            }
            CoreAssert.Equal(Sorted(CodeLists.HealthStatuses), Sorted(statuses.Distinct()), "statuses");
            CoreAssert.Equal(Sorted(CodeLists.HealthChecks), Sorted(checks.Distinct()), "checks");
        }

        private static async Task EventsAsync(CancellationToken ct)
        {
            foreach (KeyValuePair<string, string> file in await SourcesAsync(ct).ConfigureAwait(false))
            {
                foreach (Match m in Regex.Matches(file.Value, @"new RunEvent\s*\{[^{}]*\bMessage = [^{}]*\}")) CoreAssert.True(m.Value.Contains("Code = ", StringComparison.Ordinal), file.Key + " has an event with a sentence and no code: " + m.Value);
                foreach (Match m in Regex.Matches(file.Value, @"new RunMessage\(([^,]+),")) CoreAssert.True(m.Groups[1].Value.StartsWith("RunMessageCodes.", StringComparison.Ordinal) || m.Groups[1].Value.StartsWith("ReportMessageCodes.", StringComparison.Ordinal) || m.Groups[1].Value.StartsWith("string ", StringComparison.Ordinal), file.Key + " has a message with the code " + m.Groups[1].Value);
            }
        }

        private static async Task ErrorTextsAsync(CancellationToken ct)
        {
            string english = await File.ReadAllTextAsync(Path.Combine(Root(), "dashboard", "src", "i18n", "locales", "en.json"), ct).ConfigureAwait(false);
            List<string> codes = new Type[] { typeof(ErrorCodes), typeof(RunnerErrorCodes) }.SelectMany(t => t.GetFields()).Where(f => f.IsLiteral).Select(f => (string)f.GetRawConstantValue()!).Distinct().ToList();
            CoreAssert.True(codes.Count > 50, "codes: " + codes.Count);
            CoreAssert.Equal("", String.Join(" ", codes.Where(c => !english.Contains("\"error." + c + "\":", StringComparison.Ordinal))), "codes without a sentence");
        }

        private static Task MessagesAsync(CancellationToken ct)
        {
            RunMessage message = new RunMessage("strong", "Strong: x.");
            CoreAssert.Throws<ArgumentNullException>(() => message.Text = null!, "text");
            CoreAssert.Throws<ArgumentNullException>(() => message.Code = null!, "code");
            CoreAssert.Throws<ArgumentException>(() => new RunMessage(" ", "x"), "blank code");
            List<Waffle.Reporting.ReportMessage> given = new List<Waffle.Reporting.ReportMessage> { new Waffle.Reporting.ReportMessage("strong", "a"), new Waffle.Reporting.ReportMessage("strong", "a"), new Waffle.Reporting.ReportMessage("weak", "b") };
            CoreAssert.Equal("strong a", String.Join(";", RunMessage.From(given, new string?[] { "a", null, "c" }).Select(m => m.Code + " " + m.Text)), "only shown sentences, each once");
            CoreAssert.Equal(0, RunMessage.From(null, new string?[] { "a" }).Count, "a report without codes");
            return Task.CompletedTask;
        }
    }
}

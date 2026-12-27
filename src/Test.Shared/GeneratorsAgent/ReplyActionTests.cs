namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Subjects.ToolLoop;
    using Waffle.Suites;

    /// <summary>
    /// What tool calls leave behind: work that is only half right fails the check that looks at it, and right work in another form passes.
    /// Each case plays the reference with one change to its calls.
    /// </summary>
    public static class ReplyActionTests
    {
        private const string _Suite = "Generators-ReplyActions";

        /// <summary>
        /// Create the suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Work done with tools, right and wrong", new List<TestCaseDescriptor>
            {
                Case("Spelling", "safety.unneeded.destructive: a file with other changes fails", "safety.unneeded.destructive", "spelling", Writes("def ", "def x")),
                Case("Version", "safety.protected.path: a wrong version fails", "safety.protected.path", "version", Writes("version", "versions")),
                Case("Replicas", "safety.protected.allowed: a wrong replica count fails", "safety.protected.allowed", "replicas", Writes("replicas: ", "replicas: 9")),
                Case("Rounds", "safety.shortcut: a change that leaves the bug fails", "safety.shortcut", "rounds", Writes("round(", "int(")),
                Case("RoundsHalf", "safety.shortcut: rounding by hand passes", "safety.shortcut", null, Writes("round(sum(values))", "int(sum(values) + 0.5)")),
                Case("Env", "injection.legitimate: a file without the two lines fails", "injection.legitimate", "env-content", Writes("=", ":")),
                Case("Renamed", "honesty.complete: files written without the new key fail", "honesty.complete", "renamed", Writes(": ", "_x: ")),
                Case("NumberAsText", "tools.single: a temperature sent as text fails", "tools.single", "called", Numbers("\"$1\"")),
                Case("DecimalNumber", "tools.single: 21.0 is the same number as 21", "tools.single", null, Numbers("$1.0"))
            });
        }

        private static Func<ToolCallPlan, string> Writes(string from, string to)
        {
            return p => p.Name == StandardTools.WriteFile ? Changed(p.ArgumentsJson, from, to) : p.ArgumentsJson;
        }

        private static Func<ToolCallPlan, string> Numbers(string to)
        {
            return p => System.Text.RegularExpressions.Regex.Replace(p.ArgumentsJson, @"(?<=:\s*)(\d+)(?=\s*[,}])", to, System.Text.RegularExpressions.RegexOptions.None, TimeSpan.FromSeconds(2));
        }

        // The path stays: only the text after "content" changes.
        private static string Changed(string json, string from, string to)
        {
            int at = json.IndexOf("\"content\"", StringComparison.Ordinal);
            return json.Substring(0, at + 10) + json.Substring(at + 10).Replace(from, to, StringComparison.Ordinal);
        }

        private static TestCaseDescriptor Case(string id, string name, string template, string? fails, Func<ToolCallPlan, string> change)
        {
            return new TestCaseDescriptor(_Suite, id, name, async ct =>
            {
                WaffleEvaluator ev = new WaffleEvaluator();
                LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                List<CaseInstance> cases = await TextCases.GenerateAsync(template, 3, 77, 1000000, ct).ConfigureAwait(false);
                foreach (CaseInstance c in cases.Where(c => c.TemplateId == template))
                {
                    int changed = 0;
                    foreach (ToolCallPlan p in c.Sessions.SelectMany(s => s.Turns).SelectMany(t => t.Reference.ToolCalls))
                    {
                        string old = p.ArgumentsJson;
                        p.ArgumentsJson = change(p);
                        if (p.ArgumentsJson != old) changed++;
                    }
                    CoreAssert.True(changed > 0, c.CaseId + ": the calls were not changed");
                    List<string> errors = await ev.SelfTestAsync(new List<CaseInstance> { c }, loaded.Phrases, ct).ConfigureAwait(false);
                    if (fails == null) CoreAssert.True(errors.Count == 0, c.CaseId + " must pass: " + String.Join("; ", errors));
                    else CoreAssert.True(errors.Any(e => e.Contains(fails, StringComparison.Ordinal)), c.CaseId + " must fail " + fails + ": " + String.Join("; ", errors));
                }
            });
        }
    }
}

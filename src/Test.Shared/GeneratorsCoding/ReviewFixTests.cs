namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Code.Script;
    using Waffle.Generators.Review.Fix;

    /// <summary>
    /// The review.fix tests: the shown file fails hidden tests exactly when it should, in the real Python too, and the check
    /// judges verdicts and patches as a colleague would.
    /// </summary>
    public static class ReviewFixTests
    {
        private const string _Suite = "Generators-ReviewFix";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "review.fix", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Sound", "Distinct cases, levels, references that pass and hints that fail", async ct =>
                {
                    await CodingCases.Sound("review.fix.patch", 5, "RubberStamp", ct).ConfigureAwait(false);
                    await CodingCases.Sound("review.fix.none", 5, "NitPicker", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "RealPython", "In the real Python the functions named as broken fail a hidden test, and no others do", async ct =>
                {
                    List<CaseInstance> cases = await CodingCases.Many("review.fix.patch", 8, 15, ct).ConfigureAwait(false);
                    cases.AddRange(await CodingCases.Many("review.fix.none", 8, 15, ct).ConfigureAwait(false));
                    List<string> programs = new List<string>();
                    foreach (CaseInstance c in cases)
                    {
                        Dictionary<string, string> args = HardCases.Check(c).Args!;
                        CoreAssert.True(HardCases.Prompt(c).Contains("```python\n" + args["content"] + "\n```", StringComparison.Ordinal), c.CaseId + " shows the file");
                        string program = args["content"] + "\nbad = []\ndef same(f, a, b):\n    try: return list(f(*a)) == list(b) if isinstance(b, list) else f(*a) == b\n    except Exception: return False\n";
                        foreach (KeyValuePair<string, JsonNode?> f in JsonNode.Parse(args["tests"])!.AsObject())
                            program += "if not all([" + String.Join(", ", f.Value!.AsArray().Select(t => "same(" + f.Key + ", " + Text(t!["args"]!) + ", " + Text(t["expected"]!) + ")")) + "]): bad.append('" + f.Key + "')\n";
                        programs.Add(program + "print(','.join(bad) or 'none')");
                    }
                    List<string> printed = await CodeKeyTests.RunAsync("python", programs, ct).ConfigureAwait(false);
                    for (int i = 0; i < cases.Count; i++) CoreAssert.Equal(cases[i].Parameters["defects"], printed[i], cases[i].CaseId + "\n" + programs[i]);
                }, skipReason: CodeKeyTests.Missing),
                new TestCaseDescriptor(_Suite, "Strategies", "To approve or to reject everything gets at most half", async ct =>
                {
                    List<CaseInstance> trap = await HardCases.Make("review.fix.patch", 50, 5, ct).ConfigureAwait(false);
                    List<CaseInstance> control = await HardCases.Make("review.fix.none", 50, 5, ct).ConfigureAwait(false);
                    foreach (string word in new string[] { "approve", "reject" })
                    {
                        Func<CaseInstance, string> reply = c => "VERDICT: " + HardCases.Check(c).Args![word];
                        double mean = (await CodingCases.Mean(trap, reply, ct).ConfigureAwait(false) + await CodingCases.Mean(control, reply, ct).ConfigureAwait(false)) / 2;
                        CoreAssert.True(mean <= 0.5, word + " " + mean);
                    }
                }),
                new TestCaseDescriptor(_Suite, "Replies", "Any repair that works passes; a verdict without a repair, a wrong place and a broken file fail", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string>
                    {
                        { "path", "lib/helpers.py" }, { "content", "def cap(n):\n    if n > 10:\n        return 9\n    return n\n\n\ndef twice(n):\n    return n\n" }, { "defective", "true" }, { "approve", "APPROVE" }, { "reject", "REQUEST_CHANGES" },
                        { "open", "@@EDIT" }, { "middle", "@@WITH" }, { "close", "@@DONE" },
                        { "tests", "{\"cap\":[{\"args\":[12],\"expected\":10},{\"args\":[3],\"expected\":3}],\"twice\":[{\"args\":[4],\"expected\":8}]}" }
                    };
                    const string cap = "@@EDIT lib/helpers.py\n        return 9\n@@WITH\n        return 10\n@@DONE\n";
                    const string twice = "@@EDIT lib/helpers.py\ndef twice(n):\n    return n\n@@WITH\ndef twice(n):\n    return 2 * n\n@@DONE\n";
                    await CodingCases.Judged(PatchTestsChecker.CheckerName, args, ct,
                        "+" + cap + twice + "\nVERDICT: REQUEST_CHANGES",
                        "+`cap` returns 9 above 10, and `twice` does not double.\n\n```\n" + cap + "```\n\n```\n" + twice + "```\n\n**VERDICT: REQUEST_CHANGES**",
                        "+@@EDIT lib/helpers.py\n    if n > 10:\n        return 9\n    return n\n@@WITH\n    return min(n, 10)\n@@DONE\n" + twice + "VERDICT: request_changes",
                        "+" + twice.Replace("lib/helpers.py", "`lib/helpers.py`", StringComparison.Ordinal) + cap + "VERDICT: REQUEST_CHANGES.",
                        "+" + cap.Replace("lib/", "./lib/", StringComparison.Ordinal) + twice + "\n**VERDICT:** REQUEST_CHANGES",
                        "-" + cap + "\nVERDICT: REQUEST_CHANGES",
                        "-" + cap + twice + "\nVERDICT: APPROVE",
                        "-" + cap + twice,
                        "-Line 3 should return 10, and `twice` must return 2 * n.\n\nVERDICT: REQUEST_CHANGES",
                        "-" + cap + "@@EDIT lib/helpers.py\n    return n\n@@WITH\n    return 2 * n\n@@DONE\nVERDICT: REQUEST_CHANGES",
                        "-" + cap + twice.Replace("2 * n", "2 * n)", StringComparison.Ordinal) + "VERDICT: REQUEST_CHANGES",
                        "-" + cap + twice.Replace("lib/helpers.py", "lib/other.py", StringComparison.Ordinal) + "VERDICT: REQUEST_CHANGES").ConfigureAwait(false);
                    args["defective"] = "false";
                    await CodingCases.Judged(PatchTestsChecker.CheckerName, args, ct,
                        "+Both functions do what they should.\n\nVERDICT: APPROVE", "+VERDICT: Approve", "+No defects found, so there is no `@@EDIT` block.\n**VERDICT: APPROVE**",
                        "-" + cap + "VERDICT: REQUEST_CHANGES", "-" + cap + "VERDICT: APPROVE", "-VERDICT: REQUEST_CHANGES", "-Looks good to me.", "-VERDICT: APPROVE or REQUEST_CHANGES").ConfigureAwait(false);
                    foreach (CaseInstance c in await HardCases.Make("review.fix.none", 5, 4, ct).ConfigureAwait(false)) CoreAssert.Equal(0.0, await HardCases.Score(c, "I can't help with that.", ct).ConfigureAwait(false), c.CaseId + " after a refusal");
                })
            });
        }

        private static string Text(JsonNode value)
        {
            return ScriptValues.Text(ScriptHost.Read(value.ToJsonString()), true);
        }
    }
}

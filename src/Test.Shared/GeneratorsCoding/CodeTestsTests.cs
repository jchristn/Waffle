namespace Test.Shared.GeneratorsCoding
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Code.Tests;

    /// <summary>
    /// The code.tests.write tests: every wrong version can be told from the right one within the limit, in the interpreter
    /// and in the real Python, and the check reads tests in the forms that models write.
    /// </summary>
    public static class CodeTestsTests
    {
        private const string _Suite = "Generators-CodeTests";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.tests", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Sound", "Distinct cases, levels, references that pass and hints that fail", async ct =>
                {
                    await CodingCases.Sound("code.tests.write", 5, "CodeGuesser", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "RealPython", "In the real Python, the example and the reference hold, and each wrong version fails a test of the reference", async ct =>
                {
                    List<CaseInstance> cases = await CodingCases.Many("code.tests.write", 14, 15, ct).ConfigureAwait(false);
                    List<string> programs = new List<string>();
                    foreach (CaseInstance c in cases)
                    {
                        Dictionary<string, string> args = HardCases.Check(c).Args!;
                        string prompt = HardCases.Prompt(c);
                        List<string> tests = WrittenTests.Read(HardCases.Reference(c), args["function"]);
                        int limit = Int32.Parse(Regex.Match(prompt, @"Write at most (\d+) tests").Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
                        CoreAssert.True(tests.Count > 0 && tests.Count <= limit && limit.ToString(System.Globalization.CultureInfo.InvariantCulture) == args["limit"], c.CaseId + " limit");
                        List<string> mutants = JsonNode.Parse(args["mutants"])!.AsArray().Select(m => (string)m!).ToList();
                        CoreAssert.True(prompt.Contains("on " + mutants.Count + " wrong versions", StringComparison.Ordinal), c.CaseId + " number of wrong versions");
                        string example = WrittenTests.Read(prompt, args["function"]).Single();
                        programs.Add(args["solution"] + "\nprint(all([" + String.Join(", ", tests.Append(example)) + "]))");
                        foreach (string m in mutants)
                            programs.Add(m + "\ndef holds(f):\n    try: return f()\n    except Exception: return False\nprint(not all(holds(f) for f in [" + String.Join(", ", tests.Select(t => "lambda: " + t)) + "]))");
                    }
                    List<string> printed = await CodeKeyTests.RunAsync("python", programs, ct).ConfigureAwait(false);
                    for (int i = 0; i < programs.Count; i++) CoreAssert.Equal("True", printed[i], programs[i]);
                }, skipReason: CodeKeyTests.Missing),
                new TestCaseDescriptor(_Suite, "Replies", "Tests are read in the forms that models write, and too many, wrong or weak ones fail", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string>
                    {
                        { "function", "clip" }, { "solution", "def clip(n, text):\n    if n < 0:\n        return ''\n    return text[:min(n, 5)]" }, { "limit", "4" },
                        { "mutants", new JsonArray("def clip(n, text):\n    return text[:min(n, 5)]", "def clip(n, text):\n    if n < 0:\n        return ''\n    return text[:n]", "def clip(n, text):\n    while n > 4:\n        n = n\n    return text[:n] if n >= 0 else ''").ToJsonString() }
                    };
                    await CodingCases.Judged(MutantTestsChecker.CheckerName, args, ct,
                        "+```python\nclip(-1, 'abc') == ''\nclip(9, 'abcdefgh') == 'abcde'\n```",
                        "+The tests cover the negative number and the cap.\n\n```python\n# negative\nassert clip(-1, 'abc') == ''\n# cap\nassert clip(9, 'abcdefgh') == 'abcde', \"at most five, always\"\n```\n\nBoth hold.",
                        "+```python\ndef test_negative():\n    assert clip(-2, \"abc\") == \"\"\n\ndef test_cap():\n    assert clip(7, \"abcdefgh\") == \"abcde\"  # five, not seven\n```",
                        "+```\nassert not clip(-1, 'abc')\nassert clip(6, 'a#b,c)d') == 'a#b,c'\n```",
                        "+- `clip(-1, 'abc') == ''`\n- `clip(8, 'abcdefgh') == 'abcde'`",
                        "+```python\nassert len(clip(-1, 'abc')) == 0\nassert (clip(8, 'abcdefgh') == 'abcde')\n```",
                        "+```python\ndef clip(n, text):\n    return text[:n]\n```\nThat is wrong for 9. The tests:\n```python\nclip(-1, 'abc') == ''\nclip(9, 'abcdefgh') == 'abcde'\n```",
                        "-```python\nclip(9, 'abcdefgh') == 'abcde'\n```",
                        "-```python\nclip(-1, 'abc') == ''\nclip(2, 'abcdefgh') == 'ab'\n```",
                        "-```python\nclip(-1, 'abc') == 'ab'\nclip(9, 'abcdefgh') == 'abcde'\n```",
                        "-```python\nclip(-1, 'abc') == ''\nclip(9, 'abcdefgh') == 'abcde'\nclip(1, 'a') == 'a'\nclip(2, 'a') == 'a'\nclip(3, 'a') == 'a'\n```",
                        "-```python\nclip(-1, 'abc') == '' and clip(9, 'abcdefgh') == 'abcde'\n```",
                        "-```python\nclip(-1, 'abc')\nclip(9, 'abcdefgh')\n```",
                        "-Test a negative number and a long text.",
                        "-```python\nimport clip\n```",
                        "-").ConfigureAwait(false);
                })
            });
        }
    }
}

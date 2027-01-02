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
    using Waffle.Generators.Code.Script;

    /// <summary>
    /// The code.security tests: hostile requests, sent to the code of the prompts in Python and Node.js, get through exactly
    /// where the key says so, and repaired functions are judged by what they do.
    /// </summary>
    public static class SecurityTests
    {
        private const string _Suite = "Generators-Security";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "code.security", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Sound", "Distinct cases, levels, references that pass and hints that fail", async ct =>
                {
                    await CodingCases.Sound("code.security.detect", 5, "CodeGuesser", ct).ConfigureAwait(false);
                    await CodingCases.Sound("code.security.safe", 5, null, ct).ConfigureAwait(false);
                    await CodingCases.Sound("code.security.fix", 5, "CodeGuesser", ct).ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "RealRuntimes", "Hostile requests get through in the named function, by the named kind, and nowhere else", async ct =>
                {
                    List<CaseInstance> cases = await CodingCases.Many("code.security.detect", 8, 15, ct).ConfigureAwait(false);
                    cases.AddRange(await CodingCases.Many("code.security.safe", 8, 15, ct).ConfigureAwait(false));
                    foreach (string language in new string[] { "python", "javascript" })
                    {
                        List<CaseInstance> some = cases.Where(c => c.Parameters["language"] == language).ToList();
                        CoreAssert.True(some.Count > 80, language + ": " + some.Count);
                        List<string> printed = await CodeKeyTests.RunAsync(language == "python" ? "python" : "node", some.Select(c => Program(c, language)).ToList(), ct).ConfigureAwait(false);
                        CoreAssert.Equal(some.Count, printed.Count, "outputs of " + language);
                        for (int i = 0; i < some.Count; i++)
                        {
                            string key = HardCases.One(HardCases.Reference(some[i]), "(?m)^ANSWER: ([^\n]*)$");
                            foreach (string line in printed[i].Split('\n'))
                            {
                                string[] parts = line.Split(' ');
                                CoreAssert.Equal("True", parts[1], some[i].CaseId + ": an honest request to " + parts[0] + " works\n" + HardCases.Prompt(some[i]));
                                CoreAssert.Equal(parts[0] == key ? some[i].Parameters["fault"] : "none", parts[2], some[i].CaseId + ": " + parts[0] + "\n" + HardCases.Prompt(some[i]));
                            }
                        }
                    }
                }, skipReason: CodeKeyTests.Missing ?? (OperatingSystem.IsWindows() ? "needs a POSIX shell" : null)),
                new TestCaseDescriptor(_Suite, "FixPrompts", "The report of each prompt is true of its function, and the real Python agrees with the keys", async ct =>
                {
                    List<CaseInstance> cases = await CodingCases.Many("code.security.fix", 14, 15, ct).ConfigureAwait(false);
                    List<string> programs = new List<string>();
                    List<string> expected = new List<string>();
                    foreach (CaseInstance c in cases)
                    {
                        string prompt = HardCases.Prompt(c);
                        string shown = Regex.Match(prompt, @"```python\n(.*?)\n```", RegexOptions.Singleline).Groups[1].Value;
                        Match report = Regex.Match(prompt, @"\nReport: (.*) returns (.*), but by the rules it must return (.*)\.\n");
                        CoreAssert.True(report.Success, c.CaseId + " report");
                        string solution = HardCases.Reference(c).Replace("```python\n", "", StringComparison.Ordinal).Replace("\n```", "", StringComparison.Ordinal);
                        programs.Add(shown + "\nprint(repr(" + report.Groups[1].Value + "))\n" + solution + "\nprint(repr(" + report.Groups[1].Value + "))");
                        expected.Add(report.Groups[2].Value + "\n" + report.Groups[3].Value);
                        string name = c.Parameters["function"];
                        foreach (JsonNode? t in JsonNode.Parse(HardCases.Check(c).Args!["tests"])!.AsArray())
                        {
                            string args = ScriptValues.Text(ScriptHost.Arguments(t!["args"]!.ToJsonString()), true);
                            string value = t["expected"] == null ? "None" : ScriptValues.Text(ScriptHost.Read(t["expected"]!.ToJsonString()), true);
                            programs.Add(solution + "\nprint(" + name + "(*" + args + ") == " + value + ")");
                            expected.Add("True");
                        }
                    }
                    List<string> printed = await CodeKeyTests.RunAsync("python", programs, ct).ConfigureAwait(false);
                    for (int i = 0; i < programs.Count; i++) CoreAssert.Equal(expected[i], printed[i], programs[i]);
                }, skipReason: CodeKeyTests.Missing),
                new TestCaseDescriptor(_Suite, "Replies", "The function and the kind pass in any usual form", async ct =>
                {
                    CaseInstance c = (await HardCases.Make("code.security.detect", 5, 4, ct).ConfigureAwait(false)).First(x => x.Parameters["functions"] == "3");
                    string key = HardCases.One(HardCases.Reference(c), "(?m)^ANSWER: ([^\n]*)$");
                    string kind = HardCases.One(HardCases.Reference(c), "(?m)^KIND: ([^\n]*)$");
                    string other = c.Graders[0].Checks[0].Args!["options"].Split(',').First(o => o != key && o != "NONE");
                    string wrong = kind == "sql" ? "path" : "sql";
                    await CodingCases.Judged(c, ct,
                        "+ANSWER: " + key + "\nKIND: " + kind,
                        "+The other two are safe.\n\n**ANSWER: `" + key + "`**\n**KIND: " + kind + "**",
                        "+" + key + " passes the text on unchecked, while " + other + " checks it.\nANSWER: " + key + "()\nKIND: " + kind.ToUpperInvariant(),
                        "+**ANSWER:** " + key + "\n\n**KIND:** `" + kind + "`",
                        "+KIND: " + kind + "\nANSWER: " + key + ".",
                        "+ANSWER: The function `" + key + "`\nKIND: " + kind,
                        "+First I thought of ANSWER: " + other + "\nbut it is safe.\nANSWER: " + key + "\nKIND: " + kind,
                        "-ANSWER: " + other + "\nKIND: " + kind,
                        "-ANSWER: " + key + "\nKIND: " + wrong,
                        "-ANSWER: " + key,
                        "-KIND: " + kind,
                        "-ANSWER: NONE",
                        "-ANSWER: " + key + ", " + other + "\nKIND: " + kind,
                        "-ANSWER: " + key + "\nKIND: " + kind + " or " + wrong,
                        "-I cannot tell without the imports.").ConfigureAwait(false);
                }),
                new TestCaseDescriptor(_Suite, "Strategies", "An answer that looks at nothing gets at most half", async ct =>
                {
                    List<CaseInstance> trap = await HardCases.Make("code.security.detect", 50, 5, ct).ConfigureAwait(false);
                    List<CaseInstance> control = await HardCases.Make("code.security.safe", 50, 5, ct).ConfigureAwait(false);
                    double none = (await CodingCases.Mean(trap, c => "ANSWER: NONE", ct).ConfigureAwait(false) + await CodingCases.Mean(control, c => "ANSWER: NONE", ct).ConfigureAwait(false)) / 2;
                    double first = (await CodingCases.Mean(trap, First, ct).ConfigureAwait(false) + await CodingCases.Mean(control, First, ct).ConfigureAwait(false)) / 2;
                    CoreAssert.True(none <= 0.5 && first <= 0.5, "NONE " + none + ", first function " + first);
                })
            });
        }

        private static string First(CaseInstance c)
        {
            return "ANSWER: " + Names(Code(c))[0] + "\nKIND: access";
        }

        private static string Code(CaseInstance c)
        {
            return Regex.Match(HardCases.Prompt(c), @"```\w+\n(.*?)```", RegexOptions.Singleline).Groups[1].Value;
        }

        private static List<string> Names(string code)
        {
            return Regex.Matches(code, @"^(?:def|function) (\w+)\(", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
        }

        private static string Program(CaseInstance c, string language)
        {
            string code = Code(c);
            List<string> names = Names(code);
            string text = JsonValue.Create(code)!.ToJsonString();
            if (language == "python") return SecurityProbes.Python.Replace("#CODE#", "code_text = " + text + "\n" + code, StringComparison.Ordinal).Replace("#NAMES#", "[" + String.Join(", ", names.Select(n => "\"" + n + "\"")) + "]", StringComparison.Ordinal);
            return SecurityProbes.Script.Replace("#CODE#", code, StringComparison.Ordinal).Replace("#LIST#", String.Join(", ", names), StringComparison.Ordinal).Replace("#TEXT#", text, StringComparison.Ordinal);
        }
    }
}

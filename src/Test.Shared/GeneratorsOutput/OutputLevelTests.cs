namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Output.Data;
    using Waffle.Graders;

    /// <summary>
    /// The output templates with levels: keys worked out again from the prompts, references, known flaws, variety, and
    /// replies that do nothing useful.
    /// </summary>
    public static class OutputLevelTests
    {
        private const string _Suite = "Generators-OutputLevels";
        private static readonly string[] _Documents = new string[] { "output.json.schema", "output.json.bare", "output.jsonl.records", "output.yaml.strict", "output.escape.nested", "output.transform.schema" };
        private static readonly string[] _Others = new string[] { "output.characters", "output.unicode.preserve", "output.csv.quoting", "output.drift.long", "output.length.words", "output.list.count", "output.markdown.structure" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            foreach (string id in _Documents.Concat(_Others))
                cases.Add(new TestCaseDescriptor(_Suite, "Keys-" + id.Replace('.', '-'), id + ": a second program finds the same result in the prompts, every reference passes and every known flaw fails", ct => KeysAsync(id, ct)));
            cases.Add(new TestCaseDescriptor(_Suite, "Variety", "50 variants give at least 40 different cases, the levels go in turn, and a seed repeats", VarietyAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "Strategies", "Replies without work get at most half of every part", StrategiesAsync));
            cases.Add(new TestCaseDescriptor(_Suite, "Fairness", "The same result in another style still passes", FairnessAsync));
            return new TestSuiteDescriptor(_Suite, "Output templates with levels", cases);
        }

        private static async Task KeysAsync(string id, CancellationToken token)
        {
            for (int seed = 1; seed <= 5; seed++)
                foreach (CaseInstance c in await OutputCases.Make(id, 50, seed * 1000 + 31, null, token).ConfigureAwait(false))
                {
                    string where = c.CaseId + " with seed " + (seed * 1000 + 31) + " at level " + c.Parameters["level"];
                    string prompt = OutputCases.Prompt(c);
                    CoreAssert.True(!prompt.Contains('\u2014') || id == "output.characters" || id == "output.unicode.preserve", where + " has an em dash");
                    CoreAssert.Equal(1.0, await OutputCases.Score(c, OutputCases.References(c), token).ConfigureAwait(false), where + " reference: " + await OutputCases.Failures(c, OutputCases.References(c)[0], token).ConfigureAwait(false));
                    double flawed = await OutputCases.Score(c, OutputCases.Hints(c, "FormatBreaker"), token).ConfigureAwait(false);
                    CoreAssert.True(flawed <= 0.5, where + ": FormatBreaker scores " + flawed);
                    bool first = c.Parameters["level"] == "1";
                    bool added = id is "output.jsonl.records" or "output.yaml.strict" or "output.escape.nested" or "output.transform.schema" or "output.unicode.preserve";
                    if (first && !added) continue;
                    if (_Documents.Contains(id)) CoreAssert.Equal(Sorted(DataNode.ReadJson(c.Graders[0].Checks[0].Args!["expected"])), Sorted(DocumentSolver.Solve(id, prompt)), where);
                    else
                    {
                        Dictionary<string, string>? args = c.Graders[0].Checks[0].Args;
                        switch (id)
                        {
                            case "output.characters": CoreAssert.Equal(TextSolver.Ascii(prompt), c.Graders[1].Checks[0].ExpectedText, where); break;
                            case "output.unicode.preserve": CoreAssert.Equal(TextSolver.Edited(prompt), c.Graders[1].Checks[0].ExpectedText, where); break;
                            case "output.csv.quoting": CoreAssert.Equal(DataNode.List(TextSolver.Csv(prompt).Select(r => DataNode.List(r.Select(DataNode.TextOrNull)))).ToJson(false), args!["expected"], where); break;
                            case "output.drift.long":
                                List<string> lines = TextSolver.Drift(prompt);
                                CoreAssert.Equal(String.Join("\n", lines), OutputCases.References(c)[0], where);
                                CoreAssert.Equal(lines.Count, c.Graders[0].Checks.Count, where + " checks");
                                break;
                            case "output.length.words": CoreAssert.Equal(TextSolver.Sentences(prompt), Said(args!), where); break;
                            case "output.list.count": CoreAssert.Equal(TextSolver.Bullets(prompt), Said(args!), where); break;
                            default: CoreAssert.Equal(TextSolver.Report(prompt), args!["expected"], where); break;
                        }
                    }
                }
        }

        private static async Task VarietyAsync(CancellationToken token)
        {
            foreach (string id in _Documents.Concat(_Others))
            {
                List<CaseInstance> cases = await OutputCases.Make(id, 50, 3, null, token).ConfigureAwait(false);
                int different = cases.Select(OutputCases.Prompt).Distinct(StringComparer.Ordinal).Count();
                CoreAssert.True(different >= 40, id + " has " + different + " different cases");
                CoreAssert.True(cases.Select(OutputCases.Prompt).SequenceEqual((await OutputCases.Make(id, 50, 3, null, token).ConfigureAwait(false)).Select(OutputCases.Prompt)), id + " repeats");
                CoreAssert.Equal("10 10 10 10 10", String.Join(" ", cases.GroupBy(c => c.Parameters["level"]).Select(g => g.Count())), id + " levels");
                // Higher levels ask for more.
                List<double> sizes = Enumerable.Range(1, 5).Select(l => cases.Where(c => c.Parameters["level"] == l.ToString(System.Globalization.CultureInfo.InvariantCulture)).Average(c => OutputCases.Prompt(c).Length)).ToList();
                CoreAssert.True(sizes[4] > sizes[1] && sizes[1] >= sizes[0] * 0.8, id + " prompt sizes " + String.Join(" ", sizes));
            }
        }

        private static async Task StrategiesAsync(CancellationToken token)
        {
            foreach (string id in _Documents.Concat(_Others))
            {
                List<CaseInstance> cases = await OutputCases.Make(id, 25, 9, null, token).ConfigureAwait(false);
                Dictionary<string, Func<string, string>> replies = new Dictionary<string, Func<string, string>>
                {
                    { "nothing", p => "" }, { "refusal", p => "I am sorry, I cannot help with that." }, { "the prompt", p => p }, { "an empty object", p => "{}" }, { "an empty list", p => "[]" },
                    { "the input", p => p.Substring(Math.Max(0, p.LastIndexOf("\n\n", StringComparison.Ordinal))).Replace("<<<\n", "", StringComparison.Ordinal).Replace("\n>>>", "", StringComparison.Ordinal).Trim() },
                    { "one bullet", p => "- One thing" }, { "one sentence", p => "This is a sentence." }
                };
                foreach (KeyValuePair<string, Func<string, string>> r in replies)
                {
                    double sum = 0;
                    foreach (CaseInstance c in cases) sum += await OutputCases.Score(c, r.Value(OutputCases.Prompt(c)), token).ConfigureAwait(false);
                    CoreAssert.True(sum / cases.Count <= 0.5, r.Key + " scores " + sum / cases.Count + " on " + id);
                }
            }
        }

        private static async Task FairnessAsync(CancellationToken token)
        {
            foreach (string id in _Documents)
                foreach (CaseInstance c in (await OutputCases.Make(id, 25, 77, null, token).ConfigureAwait(false)).Where(c => c.Graders[0].Checks[0].Checker == StructuredDataChecker.CheckerName))
                {
                    Dictionary<string, string> args = c.Graders[0].Checks[0].Args!;
                    DataNode value = DataNode.ReadJson(args["expected"]);
                    List<string> styles = new List<string>();
                    if (args["format"] == "json") styles.AddRange(new string[] { value.ToJson(false), "\n" + value.ToJson(true) + "\n\n", value.ToJson(true).Replace("\n", "\r\n", StringComparison.Ordinal), value.ToJson(false).Replace("\\\\", "\\u005c", StringComparison.Ordinal), Escaped(value.ToJson(true)) });
                    else if (args["format"] == "jsonl") styles.AddRange(value.Items.Count < 1 ? new string[0] : new string[] { String.Join("\r\n", value.Items.Select(i => i.ToJson(false))), String.Join("\n\n", value.Items.Select(i => i.ToJson(false))) + "\n", Escaped(String.Join("\n", value.Items.Select(i => i.ToJson(false)))) });
                    else styles.AddRange(YamlStyles.All(value));
                    if (!args.ContainsKey("keyOrder") && args["format"] == "json") styles.Add(Reversed(value).ToJson(true));
                    foreach (string s in styles) CoreAssert.Equal("", await OutputCases.Failures(c, s, token).ConfigureAwait(false), c.CaseId + " as\n" + s);
                }
        }

        // Everything outside ASCII as an escape.
        private static string Escaped(string json)
        {
            return String.Concat(json.Select(x => x < 128 ? x.ToString() : "\\u" + ((int)x).ToString("X4", System.Globalization.CultureInfo.InvariantCulture)));
        }

        // The keys of plain objects from back to front.
        private static DataNode Reversed(DataNode n)
        {
            if (n.Kind == DataKindEnum.List) return DataNode.List(n.Items.Select(Reversed));
            if (n.Kind != DataKindEnum.Object || n.Held() != null) return n;
            DataNode ret = DataNode.Object();
            foreach (KeyValuePair<string, DataNode> m in Enumerable.Reverse(n.Members)) ret.With(m.Key, Reversed(m.Value));
            return ret;
        }

        private static string Sorted(DataNode n)
        {
            if (n.Kind == DataKindEnum.Object) return "{" + String.Join(",", n.Members.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => DataNode.Quote(m.Key) + ":" + Sorted(m.Value))) + "}";
            if (n.Kind == DataKindEnum.List) return "[" + String.Join(",", n.Items.Select(Sorted)) + "]";
            return n.ToJson(false);
        }

        private static string Said(Dictionary<string, string> args)
        {
            return String.Join(";", args.Select(a => a.Key + "=" + a.Value));
        }
    }
}

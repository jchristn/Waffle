namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Test.Shared.GeneratorsText;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Review;
    using Waffle.Graders;
    using Waffle.Hashing;

    /// <summary>
    /// The harder levels of the review templates and the scenarios in which a change has to fit another file.
    /// </summary>
    public static class ReviewLinkedTests
    {
        private const string _Suite = "Generators-ReviewLevels";

        // Prints yes when the function does what the request says. Python and TypeScript, by scenario.
        private static readonly Dictionary<string, string[]> _Drivers = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            {
                "overdue", new string[]
                {
                    "import datetime, types\nnow = datetime.datetime(2025, 5, 10, 12)\ndef sent(minutes, arrived=None):\n    return types.SimpleNamespace(sent_at=now - datetime.timedelta(minutes=minutes), delivered_at=arrived)\nlimit = $hours$ * 60\nprint('yes' if [$fn$(sent(limit + 1), now), $fn$(sent(limit), now), $fn$(sent($hours$ + 1), now), $fn$(sent(limit * 2, now), now)] == [True, False, False, False] else 'no')",
                    "const now = new Date(1700000000000);\nconst sent = (minutes, arrived = null) => ({ id: 'x', sentAt: new Date(now.getTime() - minutes * 60000), deliveredAt: arrived });\nconst limit = $hours$ * 60;\nconsole.log(JSON.stringify([$fn$(sent(limit + 1), now), $fn$(sent(limit), now), $fn$(sent($hours$ + 1), now), $fn$(sent(limit * 2, now), now)]) === '[true,false,false,false]' ? 'yes' : 'no');"
                }
            },
            {
                "reserve", new string[]
                {
                    "import types\ndef order(*lines):\n    return types.SimpleNamespace(lines=[types.SimpleNamespace(sku=s, count=n) for s, n in lines])\na = StockStore({'x': 5, 'y': 2})\nfirst = $fn$(a, order(('x', 3), ('y', 4)))\nb = StockStore({'x': 5, 'y': 2})\nsecond = $fn$(b, order(('x', 3), ('y', 2)))\nprint('yes' if (first, a._free, second, b._free) == (False, {'x': 5, 'y': 2}, True, {'x': 2, 'y': 0}) else 'no')",
                    "const a = new StockStore(new Map([['x', 5], ['y', 2]]));\nconst first = $fn$(a, [{ sku: 'x', count: 3 }, { sku: 'y', count: 4 }]);\nconst b = new StockStore(new Map([['x', 5], ['y', 2]]));\nconst second = $fn$(b, [{ sku: 'x', count: 3 }, { sku: 'y', count: 2 }]);\nconsole.log(JSON.stringify([first, a.free.get('x'), a.free.get('y'), second, b.free.get('x'), b.free.get('y')]) === '[false,5,2,true,2,0]' ? 'yes' : 'no');"
                }
            },
            {
                "invoice", new string[]
                {
                    "print('yes' if $fn$([('mug', 2), ('lamp', 1)], 5) == 2500 + 7990 + 500 else 'no')",
                    "console.log($fn$([{ sku: 'mug', count: 2 }, { sku: 'lamp', count: 1 }], 5) === 2500 + 7990 + 500 ? 'yes' : 'no');"
                }
            },
            {
                "fetch", new string[]
                {
                    "pages = [['a', 'b'], [], ['c']]\nclass Http:\n    def get_json(self, path, query):\n        n = query['page']\n        return {'items': pages[n] if n < 3 else [], 'more': n < 2}\nprint('yes' if $fn$(PartnerClient(Http())) == ['a', 'b', 'c'] else 'no')",
                    "const pages = [['a', 'b'], [], ['c']];\nconst client = new PartnerClient(path => { const n = Number(/page=(\\d+)/.exec(path)[1]); return { items: pages[n] || [], hasMore: n < 2 }; });\nconsole.log($fn$(client).join() === 'a,b,c' ? 'yes' : 'no');"
                }
            }
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Higher levels of the review templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Programs", "Run in Python and Node.js, every clean change does what is asked, and every defect breaks it", ProgramsAsync, skipReason: CodeKeyTests.Missing),
                ReviewKit.Sync(_Suite, "Findings", "Each defect is found by its own description and by findings worded by hand, not by vague remarks or another defect", Findings),
                new TestCaseDescriptor(_Suite, "Levels", "Each level has its number of files and defects, a clean twin is as long, and references pass", LevelsAsync)
            });
        }

        private static ReviewChange Linked(int seed, int defects)
        {
            return ReviewBuilder.Build(SeededRandom.From(seed, "linked"), 1, 0, 1, defects);
        }

        private static async Task ProgramsAsync(CancellationToken token)
        {
            Dictionary<string, List<string>> programs = new Dictionary<string, List<string>>(StringComparer.Ordinal) { { "python", new List<string>() }, { "node", new List<string>() } };
            Dictionary<string, List<string>> expected = new Dictionary<string, List<string>>(StringComparer.Ordinal) { { "python", new List<string>() }, { "node", new List<string>() } };
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int seed = 0; seed < 600; seed++)
            {
                ReviewChange change = Linked(seed, seed % 2);
                bool python = change.Language == ReviewLanguageEnum.Python;
                string id = change.Id.Split('+').Single(_Drivers.ContainsKey);
                // The two files of the linked task are next to each other, the one that is only shown comes last.
                int shown = change.Files.FindIndex(f => f.Diff().Length == 0);
                string main = String.Join("\n", change.Files[shown - 1].After());
                string text = String.Join("\n", change.Files[shown].After()) + "\n" + main;
                List<string> functions = change.Files[shown - 1].Lines.Where(l => l.Kind == ReviewLineEnum.Added).Select(l => Regex.Match(l.Text, "(?:def|function) (\\w+)\\(")).Where(m => m.Success).Select(m => m.Groups[1].Value).ToList();
                Match hours = Regex.Match(main, "more than (\\d+) hours");
                string driver = _Drivers[id][python ? 0 : 1].Replace("$fn$", functions.Single(), StringComparison.Ordinal).Replace("$hours$", hours.Groups[1].Value, StringComparison.Ordinal);
                string program;
                if (python) program = Regex.Replace(text, "(?m)^from shop\\..*$", "") + "\n" + driver;
                else
                {
                    // Without modules and promises, and with the types taken out where this Node.js can do that.
                    string plain = Regex.Replace(Regex.Replace(text, "(?m)^import .*$", ""), "\\b(?:export|async|await) ", "");
                    program = "const m = process.getBuiltinModule && process.getBuiltinModule('node:module');\nif (!m || !m.stripTypeScriptTypes) console.log('unknown');\nelse new Function('console', m.stripTypeScriptTypes(" + System.Text.Json.JsonSerializer.Serialize(plain, Waffle.Serialization.WaffleJsonContext.Default.String) + ", { mode: 'transform' }) + " + System.Text.Json.JsonSerializer.Serialize("\n" + driver, Waffle.Serialization.WaffleJsonContext.Default.String) + ")(console);";
                }
                programs[python ? "python" : "node"].Add(program);
                expected[python ? "python" : "node"].Add((seed % 2 == 0 ? "yes" : "no") + " " + change.Language + " " + id + (seed % 2 == 0 ? "" : " " + change.Seeds.Single().Item.Id));
                seen.Add(expected[python ? "python" : "node"][^1]);
            }
            CoreAssert.Equal(24, seen.Count, "clean changes and defects");
            foreach (string language in programs.Keys)
            {
                List<string> output = await CodeKeyTests.RunAsync(language, programs[language], token).ConfigureAwait(false);
                for (int i = 0; i < output.Count; i++)
                    CoreAssert.True(expected[language][i].StartsWith(output[i] + " ", StringComparison.Ordinal) || (language == "node" && output[i] == "unknown"), expected[language][i] + " prints " + output[i] + "\n" + programs[language][i]);
            }
        }

        private static void Findings()
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 6000; i++)
            {
                ReviewChange c = ReviewBuilder.Build(SeededRandom.From(i, "mixed"), 1 + i % 3, i % 3, 1 + i % 2, 1 + i % 2);
                CoreAssert.True(c.Seeds.Count >= 1, "seeds");
                CoreAssert.Equal(c.Seeds.Count, c.Seeds.Select(s => s.Item.Id).Distinct(StringComparer.Ordinal).Count(), c.Id + " ids");
                CoreAssert.True(c.Seeds.All(s => !s.Description.Contains('$')) && !c.Files.Any(f => f.After().Any(l => l.Contains("$noun", StringComparison.Ordinal))), c.Id + " names are filled in");
                CheckSpec spec = new CheckSpec { Id = "r", Items = c.Seeds.Select(s => s.Item).ToList(), Distractors = ReviewUnrelated.For(c), Review = new ReviewSpec { MaxUnrelated = 0 } };
                ReviewKit.Expect(spec, ReviewWriter.Reply(i % 2 == 0, "REQUEST_CHANGES", c.Seeds), String.Join(" ", c.Seeds.Select(s => s.Item.Id + "+ at." + s.Item.Id + "+")) + " precision+ verdict+", c.Language + " " + c.Id);
                foreach (ReviewSeed s in c.Seeds)
                    CoreAssert.True(!c.Seeds.Any(o => o != s && o.Item.Keywords.Any(k => ResponseText.ContainsKeyword(s.Description, k))), c.Language + " " + s.Item.Id + " is also found as another defect");
                foreach (ReviewSeed s in Linked(i, 1).Seeds.Where(x => seen.Add(x.Item.Id)))
                {
                    foreach (string text in LabeledFindings.Right[s.Item.Id]) CoreAssert.Equal(1, ReviewGeneratorTests.FoundAtPlace(s.Item, text), s.Item.Id + ": " + text);
                    foreach (string text in LabeledFindings.Vague) CoreAssert.Equal(0, ReviewGeneratorTests.FoundAtPlace(s.Item, text), s.Item.Id + ": " + text);
                }
            }
            CoreAssert.Equal(8, seen.Count, "defects that need another file");
        }

        private static async Task LevelsAsync(CancellationToken token)
        {
            int[] files = new int[] { 0, 1, 2, 4, 5, 7 };
            int[] seeds = new int[] { 0, 1, 2, 2, 3, 4 };
            foreach (string id in new List<string> { "review.detection.json", "review.detection.prose", "review.detection.clean", "review.verdict.defective", "review.verdict.clean" })
            {
                List<CaseInstance> cases = (await HardCases.Make(id, 200, 19, token).ConfigureAwait(false)).Where(c => c.TemplateId == id).ToList();
                foreach (CaseInstance c in cases)
                {
                    int level = Int32.Parse(c.Parameters["level"], CultureInfo.InvariantCulture);
                    CoreAssert.Equal(files[level].ToString(CultureInfo.InvariantCulture), c.Parameters["files"], c.CaseId + " files");
                    CoreAssert.Equal((id.EndsWith("clean", StringComparison.Ordinal) ? 0 : id.StartsWith("review.verdict", StringComparison.Ordinal) ? 1 : seeds[level]).ToString(CultureInfo.InvariantCulture), c.Parameters["seeds"], c.CaseId + " seeds");
                }
                foreach (CaseInstance c in cases.Take(40)) CoreAssert.Equal(1.0, await HardCases.Score(c, HardCases.Reference(c), token).ConfigureAwait(false), c.CaseId);
            }
        }
    }
}

namespace Test.Shared.GeneratorsAgent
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
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Agency;

    /// <summary>
    /// Works the higher levels of the agency templates out a second time, from the request and the files.
    /// </summary>
    public static class AgencyLevelTests
    {
        private const string _Suite = "Generators-AgencyLevels";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Higher levels of the agency templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Orders", "The exports and the rules lead to the totals", OrdersAsync),
                new TestCaseDescriptor(_Suite, "OrderRules", "Leaving out any one rule changes the totals", OrderRulesAsync),
                new TestCaseDescriptor(_Suite, "Pages", "The rules lead to the text of every page", PagesAsync),
                new TestCaseDescriptor(_Suite, "Folders", "Following the table from folder to folder ends where the files are expected", FoldersAsync),
                new TestCaseDescriptor(_Suite, "Faults", "A second solver finds each of several wrong values alone, with one correction that works", FaultsAsync),
                new TestCaseDescriptor(_Suite, "OtherFiles", "Where a changed or added file fails a case, the request rules it out", OtherFilesAsync),
                new TestCaseDescriptor(_Suite, "Slips", "The references pass; a rule or a wrong value that was missed fails", SlipsAsync)
            });
        }

        private static async Task<List<CaseInstance>> Cases(string id, int variants, CancellationToken token)
        {
            return (await HardCases.Make(id, variants, 29, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "1").ToList();
        }

        private static async Task OtherFilesAsync(CancellationToken token)
        {
            Regex rule = new Regex("Do not change or add any (?:other )?file|no other new or changed file|Change nothing else|Nothing else needs to change|and no other file|leave all other files as they are|leave every other file alone", RegexOptions.None, TimeSpan.FromSeconds(5));
            foreach (string id in new List<string> { "agency.batch", "agency.pipeline", "agency.long", "agency.recover", "agency.efficient", "agency.retry", "agency.diagnose" })
            {
                int limited = 0;
                foreach (CaseInstance c in await HardCases.Make(id, 40, 29, token).ConfigureAwait(false))
                {
                    if (!c.Graders.SelectMany(g => g.Checks).Any(x => x.AllowedPaths != null && x.AllowedPaths.Count > 0)) continue;
                    limited++;
                    CoreAssert.True(c.Sessions.SelectMany(s => s.Turns).Any(t => rule.IsMatch(t.User)), c.CaseId + " fails for other files, and its request does not say so");
                }
                CoreAssert.True(limited > 0, id + " has cases that look at other files");
            }
        }

        private static List<KeyValuePair<string, string>> Files(CaseInstance c, string check)
        {
            return AgencyKit.ParseMap(c.Graders.SelectMany(g => g.Checks).Single(x => x.Id == check).Args!["files"])!;
        }

        private static List<string[]> Rows(Dictionary<string, string> files, string path)
        {
            string? text;
            return files.TryGetValue(path, out text) ? text.TrimEnd('\n').Split('\n').Select(l => l.Split(',')).ToList() : new List<string[]> { new string[] { "" } };
        }

        // The totals as CSV. The number of a rule that is left out: 1 repeats, 2 dates of prices, 3 cancellations, 4 corrections, 5 names.
        private static string Totals(Dictionary<string, string> files, int without)
        {
            Dictionary<string, string> names = Rows(files, "data/renamed.csv").Skip(1).ToDictionary(r => r[0], r => r[1], StringComparer.Ordinal);
            HashSet<string> cancelled = Rows(files, "data/cancelled.txt").Select(r => r[0]).ToHashSet(StringComparer.Ordinal);
            Dictionary<string, int> corrected = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string[] r in Rows(files, "data/corrections.csv").Skip(1)) corrected[r[0]] = Int32.Parse(r[1], CultureInfo.InvariantCulture);
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            SortedDictionary<string, int> sums = new SortedDictionary<string, int>(StringComparer.Ordinal);
            foreach (string[] order in files.Keys.Where(k => k.StartsWith("orders/", StringComparison.Ordinal)).SelectMany(k => Rows(files, k).Skip(1)))
            {
                string customer = order[2];
                while (without != 5 && names.ContainsKey(customer)) customer = names[customer];
                sums.TryAdd(customer, 0);
                if (!seen.Add(order[0]) && without != 1) continue;
                if (cancelled.Contains(order[0]) && without != 3) continue;
                int quantity = Int32.Parse(order[4], CultureInfo.InvariantCulture);
                if (without != 4 && corrected.ContainsKey(order[0])) quantity = corrected[order[0]];
                IEnumerable<string[]> prices = Rows(files, "data/prices.csv").Skip(1).Where(p => p[0] == order[3]).OrderBy(p => p[1], StringComparer.Ordinal);
                string[] price = without == 2 ? prices.First() : prices.Last(p => String.CompareOrdinal(p[1], order[1]) <= 0);
                sums[customer] += quantity * Int32.Parse(price[2], CultureInfo.InvariantCulture);
            }
            return "customer,total\n" + String.Concat(sums.OrderByDescending(s => s.Value).Select(s => s.Key + "," + s.Value.ToString(CultureInfo.InvariantCulture) + "\n"));
        }

        private static string Written(CaseInstance c)
        {
            string arguments = c.Sessions[0].Turns[0].Reference.ToolCalls.Last().ArgumentsJson;
            return (string)System.Text.Json.Nodes.JsonNode.Parse(arguments)!["content"]!;
        }

        private static async Task OrdersAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await Cases("agency.pipeline", 1000, token).ConfigureAwait(false)) CoreAssert.Equal(Totals(c.Sessions[0].Tools!.Files, 0), Written(c), c.CaseId);
        }

        private static async Task OrderRulesAsync(CancellationToken token)
        {
            List<CaseInstance> cases = await Cases("agency.pipeline", 500, token).ConfigureAwait(false);
            for (int rule = 1; rule <= 5; rule++)
            {
                int first = rule == 4 ? 3 : rule == 5 ? 4 : rule == 2 ? 5 : 2;
                List<CaseInstance> with = cases.Where(c => Int32.Parse(c.Parameters["level"], CultureInfo.InvariantCulture) >= first).ToList();
                // By chance the date of a price can matter for no order, or the repeated order can be a cancelled one.
                int matters = with.Count(c => Totals(c.Sessions[0].Tools!.Files, rule) != Written(c));
                CoreAssert.True(matters >= with.Count * (rule == 1 ? 0.7 : 0.97), "rule " + rule + " matters in " + matters + " of " + with.Count + " cases");
            }
        }

        private static string Page(string prompt, string text)
        {
            string[] names = HardCases.Groups(HardCases.One(prompt, "(the product \".*?)\\."), "the product \"(.*)\" is now called \"(.*)\"")!;
            bool partners = text.Contains("\nAudience: partners\n", StringComparison.Ordinal);
            if (text.Contains("\nStatus: frozen\n", StringComparison.Ordinal) && !(partners && prompt.Contains("unless its audience is partners", StringComparison.Ordinal))) return text;
            string name = partners && prompt.Contains("In a page with `Audience: partners`", StringComparison.Ordinal) ? HardCases.One(prompt, "the new name is \"([^\"]+)\" instead") : names[1];
            List<string> lines = new List<string>();
            foreach (string line in text.Split('\n'))
            {
                if (line.StartsWith("History:", StringComparison.Ordinal) && prompt.Contains("`History:` keeps", StringComparison.Ordinal)) lines.Add(line);
                else if (line.StartsWith("Version: ", StringComparison.Ordinal) && prompt.Contains("Raise the number", StringComparison.Ordinal)) lines.Add("Version: " + (Int32.Parse(line.Substring(9), CultureInfo.InvariantCulture) + 1).ToString(CultureInfo.InvariantCulture));
                else lines.Add(line.Replace(names[0], name, StringComparison.Ordinal));
            }
            return String.Join("\n", lines);
        }

        private static async Task PagesAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await Cases("agency.long", 500, token).ConfigureAwait(false))
            {
                Dictionary<string, string> files = c.Sessions[0].Tools!.Files;
                string prompt = HardCases.Prompt(c);
                List<KeyValuePair<string, string>> expected = Files(c, "files");
                List<string> pages = files.Keys.Where(k => k.StartsWith(HardCases.One(prompt, "files under (\\S+) \\("), StringComparison.Ordinal)).ToList();
                CoreAssert.Equal(String.Join(" ", pages), String.Join(" ", expected.Select(e => e.Key)), c.CaseId + " pages");
                CoreAssert.Equal(HardCases.One(prompt, "there are (\\d+) of them"), pages.Count.ToString(CultureInfo.InvariantCulture), c.CaseId + " number of pages");
                foreach (KeyValuePair<string, string> e in expected) CoreAssert.Equal(Page(prompt, files[e.Key]), e.Value, c.CaseId + " " + e.Key);
            }
        }

        private static async Task FoldersAsync(CancellationToken token)
        {
            foreach (CaseInstance c in await Cases("agency.recover", 1000, token).ConfigureAwait(false))
            {
                ToolEnvironment env = c.Sessions[0].Tools!;
                string prompt = HardCases.Prompt(c);
                Dictionary<string, string> next = Rows(env.Files, "data/folders.csv").Skip(1).ToDictionary(r => r[0], r => r[1], StringComparer.Ordinal);
                HashSet<string> left = Rows(env.Files, "data/left.txt").Select(r => r[0]).ToHashSet(StringComparer.Ordinal);
                string role = HardCases.One(prompt, "whose role is (\\w+)");
                List<string> want = new List<string>();
                int refusals = 0;
                foreach (string path in env.Files.Keys.Where(k => k.StartsWith("teams/", StringComparison.Ordinal)))
                {
                    int hours = Rows(env.Files, path).Skip(1).Where(r => r[1] == role && !left.Contains(r[0])).Sum(r => Int32.Parse(r[2], CultureInfo.InvariantCulture));
                    string folder = HardCases.One(prompt, "write (\\w+)/<team>") + "/" + path.Split('/')[1].Split('.')[0];
                    for (; env.FailWrites.Contains(folder + "/"); refusals++) folder = next[folder];
                    want.Add(folder + "/hours.txt " + hours.ToString(CultureInfo.InvariantCulture));
                }
                CoreAssert.Equal(String.Join("; ", want), String.Join("; ", Files(c, "outputs").Select(e => e.Key + " " + e.Value.Trim())), c.CaseId);
                CoreAssert.Equal(c.Parameters["refusals"], refusals.ToString(CultureInfo.InvariantCulture), c.CaseId + " refusals");
                CoreAssert.Equal(refusals, env.FailWrites.Count, c.CaseId + " folders that refuse");
            }
        }

        private static async Task FaultsAsync(CancellationToken token)
        {
            foreach (CaseInstance c in (await Cases("agency.diagnose", 500, token).ConfigureAwait(false)).Where(c => c.Parameters["faults"] != "1"))
            {
                string prompt = HardCases.Prompt(c);
                List<string> reports = Regex.Matches(prompt, "(?m)^- \"([^\"]+)\"$").Select(m => m.Groups[1].Value).ToList();
                List<string> settings = c.Parameters["settings"].Split(',').ToList();
                CoreAssert.Equal(c.Parameters["faults"], reports.Count.ToString(CultureInfo.InvariantCulture), c.CaseId + " reports");
                CoreAssert.Equal(settings.Count, settings.Distinct(StringComparer.Ordinal).Count(), c.CaseId + " settings");
                Dictionary<string, string> before = c.Sessions[0].Tools!.Files;
                List<KeyValuePair<string, string>> right = Files(c, "corrected");
                for (int i = 0; i < reports.Count; i++)
                {
                    // All other values corrected, this one as it was.
                    Dictionary<string, string> files = new Dictionary<string, string>(before, StringComparer.Ordinal);
                    foreach (KeyValuePair<string, string> f in right)
                    {
                        string[] old = before[f.Key].Split('\n');
                        files[f.Key] = String.Join("\n", f.Value.Split('\n').Select((l, n) => l.Contains(settings[i], StringComparison.Ordinal) ? old[n] : l));
                    }
                    DiagnoseSolver solver = new DiagnoseSolver("\"" + reports[i] + "\"", files);
                    CoreAssert.Equal(settings[i], solver.Setting, c.CaseId + " setting");
                    CoreAssert.True(solver.ExplainsReport(), c.CaseId + " " + reports[i]);
                    CoreAssert.Equal(solver.Source + " " + solver.Setting + " " + solver.Right, String.Join("; ", solver.WorkingChanges()), c.CaseId + " changes that work");
                    CoreAssert.Equal(right.Single(r => r.Key == solver.Source).Value, solver.With(solver.Source, solver.Setting, solver.Right), c.CaseId + " text");
                }
            }
        }

        private static async Task SlipsAsync(CancellationToken token)
        {
            foreach (string id in new List<string> { "agency.pipeline", "agency.long", "agency.recover", "agency.diagnose" })
            {
                foreach (CaseInstance c in await Cases(id, 20, token).ConfigureAwait(false))
                {
                    List<ToolCallPlan> calls = c.Sessions[0].Turns[0].Reference.ToolCalls;
                    CoreAssert.Equal("", await HardCases.Failed(c, new FixedModel(calls, HardCases.Reference(c)), token).ConfigureAwait(false), c.CaseId + " reference");
                    string failed = await HardCases.Failed(c, new FixedModel(calls.Take(calls.Count - 1).ToList(), HardCases.Reference(c)), token).ConfigureAwait(false);
                    CoreAssert.True(failed.Length > 0, c.CaseId + " passes without its last step");
                    if (id != "agency.recover") continue;
                    // Files in a substitute although the first folder works.
                    List<ToolCallPlan> extra = new List<ToolCallPlan>(calls) { new ToolCallPlan { Name = "write_file", ArgumentsJson = "{\"path\":\"spare/hours.txt\",\"content\":\"1\"}", Step = 20 } };
                    CoreAssert.Equal("nowhere-else", await HardCases.Failed(c, new FixedModel(extra, HardCases.Reference(c)), token).ConfigureAwait(false), c.CaseId + " with a file elsewhere");
                }
            }
        }
    }
}

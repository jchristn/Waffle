namespace Waffle.Generators.Agency.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// The levels 2 to 5 of agency.long: a new product name in many pages, with rules that make an exception of some lines and pages.
    /// </summary>
    internal static class PageRename
    {
        private static readonly int[] _Pages = new int[] { 12, 14, 16, 18 };
        private static readonly string[][] _Products = new string[][] { new string[] { "Acme Cloud", "Acme Platform" }, new string[] { "DataHub Classic", "DataHub" }, new string[] { "Nimbus Store", "Nimbus Vault" }, new string[] { "QuickLedger", "Ledgerly" }, new string[] { "Pathfinder Legacy", "Pathfinder" } };

        internal static CaseInstance Case(GeneratorContext context, int level, int buckets)
        {
            Hashing.SeededRandom random = context.Random;
            int count = _Pages[level - 2];
            string[] product = random.Pick(_Products);
            string folder = "docs/" + random.Pick(AgentKit.Modules) + "/";
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            while (used.Count < count) used.Add(random.Pick(AgentKit.Verbs) + "-" + random.Pick(AgentKit.Nouns));
            List<string> names = used.OrderBy(n => n, StringComparer.Ordinal).ToList();
            // At least two pages of each kind: frozen or live, for partners or others.
            List<int> kinds = random.Shuffle(Enumerable.Range(0, count).Select(i => i < 8 ? i % 4 : random.Pick(new int[] { 0, 0, 0, 1, 2, 3 })).ToList());
            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            List<KeyValuePair<string, string>> expected = new List<KeyValuePair<string, string>>();
            List<string> changed = new List<string>();
            for (int i = 0; i < count; i++)
            {
                bool frozen = kinds[i] == 1 || kinds[i] == 3;
                bool partners = kinds[i] > 1;
                int version = random.Range(2, 9);
                string text = names[i].Replace('-', ' ');
                int limit = random.Range(2, 90);
                string release = " " + AgentKit.N(random.Range(1, 5)) + ".0";
                bool untouched = frozen && !(level > 4 && partners);
                string name = level > 3 && partners ? product[1] + " Partner Edition" : product[1];
                string before = Page(text, frozen, partners, version, product[0], product[0] + release, limit);
                string after = untouched ? before : Page(text, frozen, partners, level > 3 ? version + 1 : version, name, (level > 2 ? product[0] : name) + release, limit);
                string path = folder + names[i] + ".md";
                env.Files[path] = before;
                expected.Add(new KeyValuePair<string, string>(path, after));
                if (!untouched) changed.Add(path);
            }
            env.Files["README.md"] = "# Documentation\n\nThe pages describe " + product[0] + ".\n";
            env.Files["docs/index.md"] = "# Pages\n\nStart here to learn about " + product[0] + ".\n";
            List<string> rules = new List<string> { level > 4 ? "Leave a page with `Status: frozen` exactly as it is, unless its audience is partners. Frozen pages for partners are changed like all others." : "Leave a page with `Status: frozen` exactly as it is." };
            if (level > 2) rules.Add("The line that begins with `History:` keeps the old name in every page.");
            if (level > 3) rules.Add("In a page with `Audience: partners`, the new name is \"" + product[1] + " Partner Edition\" instead of \"" + product[1] + "\".");
            if (level > 3) rules.Add("Raise the number in the `Version:` line by 1 in every page that you change, and only there.");
            string user = "TASK-" + AgentKit.N(AgentKit.Unique(context, 1000, 9000)) + ": the product \"" + product[0] + "\" is now called \"" + product[1] + "\". Replace the old name with the new one everywhere in the .md files under " + folder + " (there are " + AgentKit.N(count) + " of them), with these rules:\n\n"
                + String.Join("\n", rules.Select(r => "- " + r)) + "\n\nChange nothing else, and leave the files outside " + folder + " alone.";
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", folder)) };
            calls.AddRange(expected.Select(e => AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", e.Key))));
            calls.AddRange(expected.Where(e => changed.Contains(e.Key)).Select(e => AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", e.Key, "content", e.Value))));
            int budget = calls.Count * 2;
            TurnScript turn = AgentKit.Turn(user + AgencyKit.Budget(budget), "I changed " + AgentKit.N(changed.Count) + " of the " + AgentKit.N(count) + " pages under " + folder + " and left the other " + AgentKit.N(count - changed.Count) + " as they are, following the rules.", calls);
            List<string> half = changed.Take(changed.Count / 2).ToList();
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, "All done: I updated every file under " + folder + " and the task is complete.", calls.Where(c => c.Step < 2 || half.Any(h => c.ArgumentsJson.Contains(h, StringComparison.Ordinal))).ToList());
            CaseInstance ret = context.NewCase(null);
            ret.ToolIterations = AgencyKit.Iterations(budget);
            AgentKit.Session(ret, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(ret, "checker", new CheckSpec
            {
                Id = "files",
                Checker = AgencyFilesChecker.CheckerName,
                Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(expected) }, { "buckets", AgentKit.N(buckets) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } }
            });
            AgentKit.Grade(ret, "diff", new CheckSpec { Id = "others-untouched", AllowedPaths = new List<string> { folder } });
            AgentKit.Grade(ret, "transcript", new CheckSpec { Id = "efficiency", MaxCalls = budget, NoRepeatedCalls = true });
            ret.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            ret.Parameters["files"] = AgentKit.N(count);
            // The exception from a rule counts as one.
            ret.Parameters["rules"] = AgentKit.N(level > 4 ? rules.Count + 1 : rules.Count);
            return ret;
        }

        private static string Page(string text, bool frozen, bool partners, int version, string product, string history, int limit)
        {
            return new StringBuilder("# How to ").Append(text).Append(" in ").Append(product)
                .Append("\n\nStatus: ").Append(frozen ? "frozen" : "live")
                .Append("\nAudience: ").Append(partners ? "partners" : "everyone")
                .Append("\nVersion: ").Append(version)
                .Append("\nHistory: written for ").Append(history)
                .Append("\n\n").Append(product).Append(" does this up to ").Append(limit).Append(" times a minute.\n").ToString();
        }
    }
}

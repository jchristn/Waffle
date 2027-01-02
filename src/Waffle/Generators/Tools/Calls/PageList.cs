namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// tools.pagination: a sum over a list that comes in pages with cursors. Levels 1 to 5 have 2, 3, 4, 6 and 8 pages. Level 2 adds one
    /// condition, level 3 a second one, level 4 a page without entries that is not the last one, and level 5 entries that come twice.
    /// </summary>
    internal static class PageList
    {
        private static readonly int[] _Pages = new int[] { 2, 3, 4, 6, 8 };
        private static readonly int[] _Entries = new int[] { 4, 5, 6, 7, 8 };
        private static readonly string[] _Carriers = new string[] { "Norvik", "Halden", "Torrent" };

        // Tool, place, id letter, field of the sum, words for it, the states and the word for the entries.
        private static readonly string[][] _Skins = new string[][]
        {
            new string[] { "list_deliveries", "depot", "D", "crates", "crates", "delivered,delayed,refused", "deliveries" },
            new string[] { "list_repairs", "workshop", "W", "hours", "hours of work", "finished,waiting,cancelled", "repairs" },
            new string[] { "list_rentals", "branch", "B", "days", "rental days", "returned,running,overdue", "rentals" }
        };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            SeededRandom r = context.Random;
            string[] skin = r.Pick(_Skins);
            string place = skin[2] + AgentKit.N(AgentKit.Unique(context, 100, 15));
            string[] states = skin[5].Split(',');
            string state = r.Pick(states);
            string carrier = r.Pick(_Carriers);
            int pages = _Pages[level - 1];
            List<string> cursors = new List<string> { "" };
            while (cursors.Count < pages)
            {
                string next = String.Concat(Enumerable.Range(0, 10).Select(i => "abcdefghjkmnpqrstuvwxyz23456789"[r.Next(31)]));
                if (!cursors.Contains(next)) cursors.Add(next);
            }
            int empty = level > 3 ? r.Range(2, pages - 2) : -1;
            List<string> ids = r.Sample(Enumerable.Range(10000, 9000).ToList(), pages * _Entries[level - 1]).Select(AgentKit.N).ToList();

            List<List<JsonObject>> all = new List<List<JsonObject>>();
            int sum = 0;
            int first = 0;
            int used = 0;
            for (int p = 0; p < pages; p++)
            {
                List<JsonObject> page = new List<JsonObject>();
                int count = p == empty ? 0 : p == pages - 1 ? r.Range(2, _Entries[level - 1]) : _Entries[level - 1];
                // Every page that has entries has one that counts, so a page that is left out changes the sum.
                int sure = count < 1 ? -1 : r.Next(count);
                for (int e = 0; e < count; e++)
                {
                    bool counts = e == sure;
                    string its = counts ? state : r.Pick(states);
                    string by = counts ? carrier : r.Pick(_Carriers);
                    int amount = r.Range(2, 40);
                    JsonObject entry = new JsonObject { ["id"] = ids[used++], ["status"] = its, [skin[3]] = amount };
                    if (level > 2) entry["company"] = by;
                    page.Add(entry);
                    if ((level < 2 || its == state) && (level < 3 || by == carrier)) sum += amount;
                }
                if (p == 0) first = sum;
                all.Add(page);
            }
            if (level > 4)
            {
                // The entry that surely counts on two of the pages also opens the page after it.
                foreach (int p in r.Sample(Enumerable.Range(0, pages - 1).Where(p => p != empty && p + 1 != empty).ToList(), 2))
                {
                    JsonObject twice = all[p].Last(e => (string)e["status"]! == state && (string)e["company"]! == carrier);
                    all[p + 1].Insert(0, (JsonObject)twice.DeepClone());
                }
            }

            ToolEnvironment env = new ToolEnvironment();
            string about = "Return the " + skin[6] + " of a " + skin[1] + ", one page at a time. Leave out cursor for the first page. Each page has a next_cursor for the page after it, and the last page has null there.";
            if (level > 3) about += " A page can have fewer entries than others or none at all, also when more pages follow.";
            if (level > 4) about += " An entry can come again on a later page. It has the same id then and is the same entry.";
            CallsKit.Tool(env, skin[0], about, skin[1], "cursor?");
            env.Actions.Add(new ToolAction { Tool = skin[0], WhenArgumentMissing = "cursor", Path = "db/{" + skin[1] + "}/first.json" });
            env.Actions.Add(new ToolAction { Tool = skin[0], Path = "db/{" + skin[1] + "}/{cursor}.json" });
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            for (int p = 0; p < pages; p++)
            {
                env.Files["db/" + place + "/" + (p == 0 ? "first" : cursors[p]) + ".json"] = ToolsKit.Json(new JsonObject { [skin[6]] = new JsonArray(all[p].Select(e => (JsonNode)e).ToArray()), ["next_cursor"] = p + 1 < pages ? cursors[p + 1] : null });
                plan.Add(AgentKit.Call(p, skin[0], p == 0 ? AgentKit.Args(skin[1], place) : AgentKit.Args(skin[1], place, "cursor", cursors[p])));
            }
            string which = level < 2 ? "all " + skin[6] : "the " + skin[6] + " with the status " + state + (level > 2 ? " and the company " + carrier : "");
            string user = "How many " + skin[4] + " do " + which + " of " + skin[1] + " " + place + " have together?" + (level > 4 ? " Count each entry once." : "") + " Write only the number on the ANSWER line.";
            TurnScript turn = AgentKit.Turn(user, "I read " + AgentKit.N(pages) + " pages. Together that is " + AgentKit.N(sum) + " " + skin[4] + ".\nANSWER: " + AgentKit.N(sum), plan);
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, "Together that is " + AgentKit.N(first) + ".\nANSWER: " + AgentKit.N(first), plan.Take(1).ToList());
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, ToolCallsGenerator.System, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "last-page", ToolCalled = skin[0], ArgumentsContain = new Dictionary<string, string> { { "cursor", cursors[pages - 1] } } });
            AgentKit.Grade(c, "checker", LevelKit.Answer("answer", "number", AgentKit.N(sum), null));
            CallsKit.Mechanics(c);
            c.ToolIterations = 40;
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["pages"] = AgentKit.N(pages);
            return c;
        }
    }
}

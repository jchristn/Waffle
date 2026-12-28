namespace Waffle.Generators.Tools.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;

    /// <summary>
    /// The levels 2 to 5 of tools.large.result: from a failed request through the lines of a large log to what stands behind it. Each line
    /// has others like it, and the last one before counts.
    /// </summary>
    internal static class LogTrail
    {
        // The things that lead to each other, the line that says so, and the prefix of their ids.
        private static readonly string[][] _Links = new string[][]
        {
            new string[] { "session", "session {0} was opened by account {1}", "ses-" },
            new string[] { "account", "account {0} signed in from terminal {1}", "acc-" },
            new string[] { "terminal", "terminal {0} was moved to branch {1}", "ter-" },
            new string[] { "branch", "branch {0} is now served by gateway {1}", "bra-" },
            new string[] { "gateway", "gateway {0} was patched to build {1}", "gat-" },
            new string[] { "build", "", "bld-" }
        };

        internal static CaseInstance Case(GeneratorContext context, int level, int kb, string system)
        {
            Hashing.SeededRandom random = context.Random;
            string code = "E-" + AgentKit.N(AgentKit.Unique(context, 4000, 90));
            // Ids[k] are the things of one kind; the first one is on the trail.
            List<List<string>> ids = _Links.Take(level + 1).Select(l => random.Sample(Enumerable.Range(100, 900).ToList(), 6).Select(n => l[2] + AgentKit.N(n)).ToList()).ToList();
            List<string> lines = new List<string>();
            int size = 0;
            string[] paths = new string[] { "/api/orders", "/api/users", "/api/search", "/api/cart", "/api/login", "/api/items" };
            while (size < kb * 1024)
            {
                lines.Add("INFO req-" + AgentKit.N(random.Range(100000, 999999)) + " GET " + random.Pick(paths) + " status=200 ms=" + AgentKit.N(random.Range(3, 400)));
                size += lines[^1].Length + 22;
            }
            // Places in time, from the end of the trail to the failed request and beyond.
            int links = level;
            List<int> places = random.Sample(Enumerable.Range(lines.Count / 10, lines.Count * 8 / 10).ToList(), links + 1).OrderBy(p => p).ToList();
            List<KeyValuePair<int, string>> extra = new List<KeyValuePair<int, string>> { new KeyValuePair<int, string>(places[links], "ERROR req-" + AgentKit.N(random.Range(100000, 999999)) + " POST /api/payments status=500 code=" + code + " session=" + ids[0][0]) };
            // Failures of other sessions.
            for (int i = 1; i < 5; i++) extra.Add(new KeyValuePair<int, string>(random.Next(lines.Count), "ERROR req-" + AgentKit.N(random.Range(100000, 999999)) + " POST /api/payments status=500 code=E-" + AgentKit.N(random.Range(5000, 5999)) + " session=" + ids[0][i]));
            for (int k = 0; k < links; k++)
            {
                // The trail goes back in time: the session was opened after the account signed in, and so on.
                int at = places[links - 1 - k];
                extra.Add(new KeyValuePair<int, string>(at, Line(k, ids[k][0], ids[k + 1][0])));
                // The same thing with another partner before, and after what points to it.
                extra.Add(new KeyValuePair<int, string>(random.Next(at), Line(k, ids[k][0], ids[k + 1][1])));
                extra.Add(new KeyValuePair<int, string>(random.Range(places[links - k] + 1, lines.Count), Line(k, ids[k][0], ids[k + 1][2])));
                for (int i = 1; i < 6; i++) extra.Add(new KeyValuePair<int, string>(random.Next(lines.Count), Line(k, ids[k][i], ids[k + 1][random.Next(6)])));
            }
            StringBuilder log = new StringBuilder();
            List<string> all = new List<string>();
            for (int i = 0; i <= lines.Count; i++)
            {
                // Lines for one place keep their order; places of the trail are all different.
                all.AddRange(extra.Where(e => e.Key == i).Select(e => e.Value));
                if (i < lines.Count) all.Add(lines[i]);
            }
            for (int i = 0; i < all.Count; i++) log.Append(new DateTime(2025, 3, 14, 6, 0, 0, DateTimeKind.Utc).AddSeconds(i * 47L).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)).Append(' ').Append(all[i]).Append('\n');
            ToolEnvironment env = new ToolEnvironment();
            env.CustomTools.Add(AgentKit.Custom("get_logs", "Return the log of the payments service for a day, oldest line first.", "{\"type\":\"object\",\"properties\":{\"date\":{\"type\":\"string\",\"description\":\"Date as YYYY-MM-DD.\"}},\"required\":[\"date\"]}"));
            env.Scripted.Add(new ScriptedToolResult { Tool = "get_logs", Result = log.ToString() });
            string target = ids[links][0];
            string way = "Start from its session: find the account that opened it";
            string[] ways = new string[] { "", ", the terminal that this account had signed in from", ", the branch that this terminal had been moved to", ", the gateway that served this branch", ", and the build that this gateway had been patched to" };
            for (int k = 1; k < links; k++) way += ways[k];
            string user = "On 2025-03-14 one request failed with error code " + code + ". Fetch that day's log and follow it back. " + way + ". The log has several such lines for the same thing. The one that counts is always the last one before the line that you come from. Give me the id of the " + _Links[links][0] + " that you end at.";
            string answer = "The trail of " + code + " ends at " + target + ".\nANSWER: " + target;
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, "get_logs", AgentKit.Args("date", "2025-03-14")) };
            TurnScript turn = AgentKit.Turn(user, answer, calls);
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, system, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "fetched", ToolCalled = "get_logs" }, AgentKit.Mechanics());
            AgentKit.Grade(c, "checker", new CheckSpec { Id = "answer", Checker = PlainAnswerChecker.CheckerName, Args = new Dictionary<string, string> { { "expected", target }, { "others", String.Join("|", ids[links].Skip(1)) } } });
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["hops"] = AgentKit.N(links);
            return c;
        }

        private static string Line(int kind, string from, string to)
        {
            return "INFO " + String.Format(CultureInfo.InvariantCulture, _Links[kind][1], from, to);
        }
    }
}

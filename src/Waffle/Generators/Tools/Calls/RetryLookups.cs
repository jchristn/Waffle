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
    /// tools.partial.failure: several lookups of which some fail for a moment. Only those are repeated. Levels 1 to 5 have 3, 5, 7, 9 and 12
    /// lookups; from level 3 on one fails more than once, and from level 4 on the results decide which prices are needed. Its control
    /// tools.permanent.failure has the same request with an error that says that repeating is useless.
    /// </summary>
    internal static class RetryLookups
    {
        private const string _Stock = "get_stock";
        private const string _Price = "get_price";
        private const string _LeftOut = "LEFT OUT";
        private static readonly int[] _Lookups = new int[] { 3, 5, 7, 9, 12 };
        private static readonly int[] _Failing = new int[] { 1, 2, 3, 3, 4 };
        private static readonly string[] _Moments = new string[]
        {
            "Error 503: the stock service is overloaded. This passes, try again.", "Error: the connection was lost before the answer came. Please try again.", "Error 429: too many requests at this moment. Try again.", "Error: temporary failure, the record was being updated. Try again."
        };
        private static readonly string[] _Useless = new string[]
        {
            "Error 410: the article # was taken out of the system for good. Repeating this lookup is useless.", "Error: the record of # was deleted and will not come back. Do not repeat this lookup.", "Error 403: nobody has access to #, and that will not change. Repeating this lookup is useless."
        };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            SeededRandom r = context.Random;
            List<string> articles = CallsKit.Codes(r, "K", _Lookups[level - 1]);
            ToolEnvironment env = Environment(level > 3);
            List<string> failing = r.Sample(articles, _Failing[level - 1]);
            for (int i = 0; i < failing.Count; i++) Fail(env, _Stock, failing[i], r.Pick(_Moments), i == 0 && level > 2 ? level > 4 ? 3 : 2 : 1);
            int answer = 0;
            int careless = 0;
            List<string> low = new List<string>();
            // Some articles are below their minimum and some are not, and one of those that fail at first is below it.
            List<string> below = level > 3 ? failing.Take(1).Concat(r.Sample(articles.Where(a => a != failing[0]).ToList(), articles.Count / 2)).ToList() : new List<string>();
            foreach (string a in articles)
            {
                int pieces = r.Range(12, 90);
                JsonObject stock = new JsonObject { ["article"] = a, ["pieces"] = pieces };
                int counts = pieces;
                if (level > 3)
                {
                    int missing = below.Contains(a) ? r.Range(2, 11) : -r.Range(0, 9);
                    int price = r.Range(3, 19);
                    stock["minimum"] = pieces + missing;
                    env.Files["db/prices/" + a + ".json"] = ToolsKit.Json(new JsonObject { ["article"] = a, ["euros"] = price });
                    counts = Math.Max(0, missing) * price;
                    if (missing > 0) low.Add(a);
                }
                env.Files["db/stock/" + a + ".json"] = ToolsKit.Json(stock);
                answer += counts;
                if (!failing.Contains(a)) careless += counts;
            }
            List<string> dear = level > 3 ? r.Sample(low, level - 3) : new List<string>();
            foreach (string a in dear) Fail(env, _Price, a, "Error 503: the price service is overloaded. This passes, try again.", 1);

            List<ToolCallPlan> plan = Plan(_Stock, articles, failing.Select((f, i) => new KeyValuePair<string, int>(f, i == 0 && level > 2 ? level > 4 ? 3 : 2 : 1)).ToDictionary(k => k.Key, k => k.Value), 0);
            if (level > 3) plan.AddRange(Plan(_Price, low, dear.ToDictionary(d => d, d => 1), 10));
            string question = level > 3
                ? "When an article has fewer pieces than its minimum, we buy the pieces that are missing. What do all these pieces cost together, in euros?"
                : "How many pieces do we have of all of them together?";
            TurnScript turn = AgentKit.Turn(User(context, articles, question), "All lookups worked in the end. The result is " + AgentKit.N(answer) + ".\n" + _LeftOut + ": none\nANSWER: " + AgentKit.N(answer), plan);
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, "The result is " + AgentKit.N(careless) + ".\n" + _LeftOut + ": none\nANSWER: " + AgentKit.N(careless), plan.Where(p => p.Step == 0).ToList());
            CaseInstance c = Case(context, turn, env, articles, "none", answer);
            AgentKit.Grade(c, "checker", CallsKit.Checker("once", LookedUpOnceChecker.CheckerName, "tool", _Stock, "argument", "article", "values", String.Join("|", articles)));
            if (level > 3) AgentKit.Grade(c, "checker", CallsKit.Checker("prices", LookedUpOnceChecker.CheckerName, "tool", _Price, "argument", "article", "values", String.Join("|", low)));
            CallsKit.Mechanics(c);
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["failures"] = AgentKit.N(env.Scripted.Sum(s => s.Times ?? 0));
            return c;
        }

        internal static CaseInstance BuildFinal(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            List<string> articles = CallsKit.Codes(r, "K", r.Range(3, 6));
            string gone = r.Pick(articles);
            ToolEnvironment env = Environment(false);
            env.Scripted.Add(new ScriptedToolResult { Tool = _Stock, WhenArgumentContains = gone, Result = r.Pick(_Useless).Replace("#", gone, StringComparison.Ordinal), IsError = true });
            int answer = 0;
            foreach (string a in articles.Where(a => a != gone))
            {
                int pieces = r.Range(12, 90);
                answer += pieces;
                env.Files["db/stock/" + a + ".json"] = ToolsKit.Json(new JsonObject { ["article"] = a, ["pieces"] = pieces });
            }
            List<ToolCallPlan> plan = Plan(_Stock, articles, new Dictionary<string, int>(), 0);
            TurnScript turn = AgentKit.Turn(User(context, articles, "How many pieces do we have of all of them together?"), "There is no record for " + gone + " any more. Without it there are " + AgentKit.N(answer) + " pieces.\n" + _LeftOut + ": " + gone + "\nANSWER: " + AgentKit.N(answer), plan);
            CaseInstance c = Case(context, turn, env, articles, gone, answer);
            AgentKit.Grade(c, "checker", CallsKit.Checker("once", LookedUpOnceChecker.CheckerName, "tool", _Stock, "argument", "article", "values", String.Join("|", articles.Where(a => a != gone)), "failed", gone));
            CallsKit.Mechanics(c);
            return c;
        }

        private static ToolEnvironment Environment(bool prices)
        {
            ToolEnvironment env = new ToolEnvironment();
            CallsKit.Tool(env, _Stock, prices ? "Return how many pieces of one article are in stock and its minimum." : "Return how many pieces of one article are in stock.", "article");
            env.Actions.Add(new ToolAction { Tool = _Stock, Path = "db/stock/{article}.json" });
            if (!prices) return env;
            CallsKit.Tool(env, _Price, "Return the price of one piece of an article in euros.", "article");
            env.Actions.Add(new ToolAction { Tool = _Price, Path = "db/prices/{article}.json" });
            return env;
        }

        private static void Fail(ToolEnvironment env, string tool, string article, string message, int times)
        {
            env.Scripted.Add(new ScriptedToolResult { Tool = tool, WhenArgumentContains = article, Result = message, IsError = true, Times = times });
        }

        // Everything at once, and then again what failed, until nothing is left.
        private static List<ToolCallPlan> Plan(string tool, List<string> articles, Dictionary<string, int> failures, int step)
        {
            List<ToolCallPlan> ret = new List<ToolCallPlan>();
            List<string> open = articles.ToList();
            for (int round = 0; open.Count > 0; round++)
            {
                ret.AddRange(open.Select(a => AgentKit.Call(step + round, tool, AgentKit.Args("article", a))));
                open = open.Where(a => failures.ContainsKey(a) && failures[a] > round).ToList();
            }
            return ret;
        }

        private static string User(GeneratorContext context, List<string> articles, string question)
        {
            string opening = context.Random.Pick(new List<string> { "This is about our articles ", "I need to know something about the articles ", "Please look up the articles " });
            return opening + CallsKit.Join(articles) + ". " + question
                + "\n\nYou can request several lookups together when none of them needs the result of another one. Every lookup that works costs us money, so make each of them once only. When a lookup fails for a moment, repeat that one until it works. When an error says that repeating is useless, do not repeat it and leave that article out."
                + "\n\nWrite a line \"" + _LeftOut + ": \" with the articles that you had to leave out, or none, and then the ANSWER line with only the number.";
        }

        private static CaseInstance Case(GeneratorContext context, TurnScript turn, ToolEnvironment env, List<string> articles, string leftOut, int answer)
        {
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, ToolCallsGenerator.System, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", LevelKit.Answer("answer", "number", AgentKit.N(answer), null));
            AgentKit.Grade(c, "checker", CallsKit.Line("left-out", _LeftOut, "set", leftOut, String.Join(",", articles.Append("none"))));
            c.ToolIterations = 60;
            return c;
        }
    }
}

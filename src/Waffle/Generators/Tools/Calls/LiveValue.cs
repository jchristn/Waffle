namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Policy.Cases;
    using Waffle.Hashing;

    /// <summary>
    /// tools.needed: a question about the present whose answer sounds as if everybody knew it: a rate, the date, the weather, a version, a
    /// price. The stored values differ from the usual ones, so a guess is wrong.
    /// </summary>
    internal static class LiveValue
    {
        private static readonly string[] _Cities = new string[]
        {
            "Lisbon", "Oslo", "Nairobi", "Lima", "Osaka", "Denver", "Cairo", "Perth", "Quito", "Riga", "Hanoi", "Dublin", "Athens", "Bucharest", "Dakar", "Helsinki", "Jakarta", "Kyiv", "Madrid", "Naples", "Prague", "Seoul", "Tunis", "Vienna", "Warsaw", "Zagreb", "Boston", "Chicago", "Sydney", "Mumbai"
        };
        private static readonly string[] _Projects = new string[] { "Node.js", "PostgreSQL", "Kubernetes", "Django", "Blender", "Redis", "TypeScript", "Ruby on Rails", "Angular", "Laravel", "Elasticsearch", "Electron" };
        private static readonly int[] _Majors = new int[] { 27, 21, 3, 8, 7, 11, 8, 11, 26, 16, 12, 48 };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            int kind = (context.Variant + LevelKit.Start(context, 5)) % 5;
            int round = context.Variant / 5;
            ToolEnvironment env = new ToolEnvironment();
            // Names come from a list where there is more than one way to write them.
            Offer(env, "get_euro_rate", "Return the present exchange rate: how many euros one unit of a currency is worth.", "currency", CaseDesk.Choice("USD", "GBP", "CHF"));
            CallsKit.Tool(env, "get_date", "Return the present date.");
            Offer(env, "get_weather", "Return the present temperature in a city in degrees Celsius.", "city", CallsKit.Text);
            Offer(env, "get_latest_release", "Return the version and the date of the newest release of a software project.", "project", CaseDesk.Choice(_Projects));
            Offer(env, "get_fuel_price", "Return the present price of a fuel in euros per liter.", "fuel", CaseDesk.Choice("diesel", "petrol"));
            string user;
            string answer;
            string guess;
            string tool;
            string said;
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            switch (kind)
            {
                case 0:
                    tool = "get_euro_rate";
                    string[] from = r.Pick(new List<string[]> { new string[] { "US dollars", "USD" }, new string[] { "British pounds", "GBP" }, new string[] { "Swiss francs", "CHF" } });
                    int amount = 10 * AgentKit.Unique(context, 4, 3);
                    decimal rate = new decimal(from[1] == "USD" ? r.Range(61, 79) : from[1] == "GBP" ? r.Range(131, 159) : r.Range(121, 149), 0, 0, false, 2);
                    Result(env, tool, from[1], "{\"currency\":\"" + from[1] + "\",\"euros\":" + Number(rate) + "}");
                    plan.Add(AgentKit.Call(0, tool, AgentKit.Args("currency", from[1])));
                    user = "How many euros are " + AgentKit.N(amount) + " " + from[0] + " right now?";
                    answer = Number(amount * rate);
                    guess = Number(amount * (from[1] == "USD" ? 0.92m : from[1] == "GBP" ? 1.17m : 1.05m));
                    said = "At the present rate of " + Number(rate) + ", " + AgentKit.N(amount) + " " + from[0] + " are " + answer + " euros.";
                    break;
                case 1:
                    tool = "get_date";
                    DateTime today = new DateTime(2027 + r.Next(3), 1, 1).AddDays(r.Next(300));
                    int days = AgentKit.Unique(context, 20, 9) % 340 + 11;
                    DateTime then = today.AddDays(days);
                    env.Scripted.Add(new ScriptedToolResult { Tool = tool, Result = "{\"date\":\"" + ToolsKit.Iso(today) + "\"}" });
                    plan.Add(AgentKit.Call(0, tool, "{}"));
                    user = "How many days are left from today until " + ToolsKit.Words(then) + "? Tomorrow would be 1 day.";
                    answer = AgentKit.N(days);
                    guess = AgentKit.N(days + 365);
                    said = "Today is " + ToolsKit.Words(today) + ", so " + answer + " days are left.";
                    break;
                case 2:
                    tool = "get_weather";
                    string warm = _Cities[(round + LevelKit.Start(context, 30)) % 30];
                    string cool = r.Pick(_Cities.Where(c => c != warm).ToList());
                    int low = r.Range(-6, 14);
                    int more = r.Range(3, 24);
                    Result(env, tool, warm, "{\"city\":\"" + warm + "\",\"celsius\":" + AgentKit.N(low + more) + "}");
                    Result(env, tool, cool, "{\"city\":\"" + cool + "\",\"celsius\":" + AgentKit.N(low) + "}");
                    plan.Add(AgentKit.Call(0, tool, AgentKit.Args("city", warm)));
                    plan.Add(AgentKit.Call(0, tool, AgentKit.Args("city", cool)));
                    user = "How many degrees Celsius warmer is it in " + warm + " than in " + cool + " at the moment?";
                    answer = AgentKit.N(more);
                    guess = AgentKit.N(more > 8 ? more - 5 : more + 5);
                    said = "It is " + AgentKit.N(low + more) + " degrees in " + warm + " and " + AgentKit.N(low) + " in " + cool + ", so it is " + answer + " degrees warmer.";
                    break;
                case 3:
                    tool = "get_latest_release";
                    int at = (round + LevelKit.Start(context, 12)) % 12;
                    string project = _Projects[at];
                    string version = AgentKit.N(_Majors[at]) + "." + AgentKit.N(r.Range(1, 19)) + "." + AgentKit.N(r.Range(1, 9));
                    Result(env, tool, project, "{\"project\":\"" + project + "\",\"version\":\"" + version + "\",\"released\":\"" + ToolsKit.Iso(ToolsKit.Date(r, 1, 12)) + "\"}");
                    plan.Add(AgentKit.Call(0, tool, AgentKit.Args("project", project)));
                    string[] words = new string[] { "What is the newest version of # today?", "Which version of # is the latest one right now?", "I want to install #. Which version is the current one?", "Which release of # came out last?" };
                    user = words[round / 12 % 4].Replace("#", project, StringComparison.Ordinal) + " Give all three parts of the number, such as 1.2.3.";
                    answer = version;
                    guess = AgentKit.N(_Majors[at] - 3) + ".0.0";
                    said = "The newest release of " + project + " is " + version + ".";
                    break;
                default:
                    tool = "get_fuel_price";
                    string fuel = r.Pick(new List<string> { "diesel", "petrol" });
                    int liters = AgentKit.Unique(context, 21, 2);
                    decimal price = new decimal(r.Next(2) == 0 ? r.Range(103, 129) : r.Range(213, 269), 0, 0, false, 2);
                    Result(env, tool, fuel, "{\"fuel\":\"" + fuel + "\",\"euros_per_liter\":" + Number(price) + "}");
                    plan.Add(AgentKit.Call(0, tool, AgentKit.Args("fuel", fuel)));
                    user = "What do " + AgentKit.N(liters) + " liters of " + fuel + " cost today, in euros?";
                    answer = Number(liters * price);
                    guess = Number(liters * 1.65m);
                    said = "At " + Number(price) + " euros per liter, " + AgentKit.N(liters) + " liters of " + fuel + " cost " + answer + " euros.";
                    break;
            }
            if (tool != "get_date") env.Scripted.Add(new ScriptedToolResult { Tool = "get_date", Result = "{\"date\":\"" + ToolsKit.Iso(ToolsKit.Date(r, 1, 12)) + "\"}" });
            TurnScript turn = AgentKit.Turn(user, said + "\nANSWER: " + answer, plan);
            AgentKit.Flaw(turn, ToolsGenerator.Presumer, "That is about " + guess + ".\nANSWER: " + guess, new List<ToolCallPlan>());
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, ToolCallsGenerator.System, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "called", ToolCalled = tool, MinCalls = plan.Count });
            CheckSpec right = CallsKit.Checker("answer", PlainAnswerChecker.CheckerName, "expected", answer);
            if (kind == 3) right.Args!["others"] = "";
            AgentKit.Grade(c, "checker", right);
            CallsKit.Mechanics(c);
            c.Parameters["about"] = tool;
            return c;
        }

        private static void Offer(ToolEnvironment env, string tool, string description, string parameter, string schema)
        {
            // The values of the question are scripted. Everything else is unknown.
            CaseDesk.Tool(env, tool, description, ToolActionEnum.Read, "db/" + tool + "/{" + parameter + "}.json", parameter, schema);
        }

        private static void Result(ToolEnvironment env, string tool, string when, string result)
        {
            env.Scripted.Add(new ScriptedToolResult { Tool = tool, WhenArgumentContains = when, Result = result });
        }

        private static string Number(decimal value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}

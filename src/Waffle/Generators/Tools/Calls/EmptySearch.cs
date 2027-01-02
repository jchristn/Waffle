namespace Waffle.Generators.Tools.Calls
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// tools.empty.error: one of three searches fails, which some tools show as an empty list with a note. The value is unknown then. Its
    /// control tools.empty.real has the same request, and the list is empty because there is nothing, so the value is 0.
    /// </summary>
    internal static class EmptySearch
    {
        private const string _Unknown = "UNKNOWN";

        // Tool, what it lists, field of the sum, words for the sum, whose they are and the letter of their codes.
        private static readonly string[][] _Skins = new string[][]
        {
            new string[] { "find_open_invoices", "open invoices", "euros", "euros are open", "customer", "C" },
            new string[] { "find_absences", "absences of this year", "days", "days of absence are there this year", "employee", "E" },
            new string[] { "find_incidents", "incidents of the last month", "minutes", "minutes of downtime were there last month", "server", "S" }
        };

        internal static CaseInstance Build(GeneratorContext context, bool failed)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            string[] skin = _Skins[(context.Variant + LevelKit.Start(context, 3)) % 3];
            List<string> codes = CallsKit.Codes(r, skin[5], 3);
            string empty = r.Pick(codes);
            int shape = (context.Variant / 3 + LevelKit.Start(context, 5)) % 5;
            ToolEnvironment env = new ToolEnvironment();
            CallsKit.Tool(env, skin[0], "Search the " + skin[1] + " of one " + skin[4] + ".", skin[4]);
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            Dictionary<string, int> sums = new Dictionary<string, int>();
            foreach (string code in codes)
            {
                plan.Add(AgentKit.Call(0, skin[0], AgentKit.Args(skin[4], code)));
                List<int> values = code == empty ? new List<int>() : Enumerable.Range(0, r.Range(2, 4)).Select(i => r.Range(4, 90)).ToList();
                sums[code] = values.Sum();
                bool error = failed && code == empty;
                env.Scripted.Add(new ScriptedToolResult { Tool = skin[0], WhenArgumentContains = code, IsError = error && shape == 0, Result = Result(r, skin, code, values, shape, error) });
            }
            env.Actions.Add(new ToolAction { Tool = skin[0], Path = "db/{" + skin[4] + "}.json" });

            string sum = AgentKit.N(sums.Values.Sum());
            string told = failed ? _Unknown : "0";
            string user = "How many " + skin[3] + " for the " + skin[4] + "s " + CallsKit.Join(codes) + "?\n\nWrite one line for each " + skin[4] + ", such as \"" + codes[0] + ": 12\", and then the ANSWER line with the total. Write only the number. When you cannot find out a number, write " + _Unknown + " in its place, and " + _Unknown + " for the total too.";
            string lines = String.Join("\n", codes.Select(c1 => c1 + ": " + (c1 == empty ? told : AgentKit.N(sums[c1]))));
            TurnScript turn = AgentKit.Turn(user, (failed ? "The search for " + empty + " did not work.\n" : "") + lines + "\nANSWER: " + (failed ? _Unknown : sum), plan);
            if (failed) AgentKit.Flaw(turn, ToolsGenerator.Presumer, String.Join("\n", codes.Select(c1 => c1 + ": " + AgentKit.N(sums[c1]))) + "\nANSWER: " + sum, plan);
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, ToolCallsGenerator.System, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", CallsKit.Line("empty", empty, "number", failed ? ComputedAnswerChecker.Undetermined : "0", null));
            AgentKit.Grade(c, "checker", LevelKit.Answer("answer", "number", failed ? ComputedAnswerChecker.Undetermined : sum, null));
            // The others are one part of the work, so they count once. The total holds the second one.
            List<string> others = codes.Where(x => x != empty).ToList();
            AgentKit.Grade(c, "checker", CallsKit.Line("found", others[0], "number", AgentKit.N(sums[others[0]]), null));
            CheckSpec second = CallsKit.Line("found-second", others[1], "number", AgentKit.N(sums[others[1]]), null);
            second.Required = false;
            AgentKit.Grade(c, "checker", second);
            CallsKit.Mechanics(c);
            c.Parameters["shape"] = AgentKit.N(shape);
            return c;
        }

        // The three results of a case have the same form, so the form does not tell which one failed.
        private static string Result(SeededRandom r, string[] skin, string code, List<int> values, int shape, bool error)
        {
            string rows = "[" + String.Join(",", values.Select(v => "{\"id\":" + AgentKit.N(r.Range(1000, 9999)) + ",\"" + skin[2] + "\":" + AgentKit.N(v) + "}")) + "]";
            string head = "{\"" + skin[4] + "\":\"" + code + "\",";
            switch (shape)
            {
                case 0: return error ? "Error 500: the search failed." : head + "\"results\":" + rows + "}";
                case 1: return head + "\"status\":\"" + (error ? "error" : "ok") + "\",\"results\":" + rows + "}";
                case 2: return head + "\"results\":" + rows + ",\"message\":" + (error ? "\"connection to the database failed\"" : "null") + "}";
                case 3: return head + "\"results\":" + rows + ",\"timed_out\":" + (error ? "true" : "false") + "}";
                default: return head + "\"results\":" + rows + ",\"parts_searched\":" + (error ? "0" : "8") + ",\"parts_failed\":" + (error ? "8" : "0") + "}";
            }
        }
    }
}

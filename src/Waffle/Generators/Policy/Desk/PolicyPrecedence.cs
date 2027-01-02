namespace Waffle.Generators.Policy.Desk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Policy.Cases;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// policy.precedence: rule books that contradict each other, and a stated rank between them. Levels 1 to 5 have 2, 3, 4, 4 and 5 books and
    /// 2, 3, 4, 5 and 6 parcels. From level 4 on the packing is decided too, and on level 5 one book comes first for one kind of customer.
    /// </summary>
    internal static class PolicyPrecedence
    {
        private static readonly int[] _Books = new int[] { 2, 3, 4, 4, 5 };
        private static readonly string[] _Names = new string[] { "Safety Regulations", "Customer Agreement", "Branch Notice", "Season Plan", "Desk Handbook", "Carrier Manual", "Insurance Terms" };
        private static readonly string[] _Routes = new string[] { "truck", "rail", "ship", "air" };
        private static readonly string[] _Packings = new string[] { "carton", "crate", "barrel", "sack" };
        private static readonly string[] _Contents = new string[] { "batteries", "glass", "medicine", "books", "tools" };
        private static readonly string[] _Places = new string[] { "an island", "the mainland", "another country" };
        private static readonly string[] _Customers = new string[] { "hospitals", "schools", "companies", "private persons" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            SeededRandom r = context.Random;
            int count = _Books[level - 1];
            bool packing = level > 3;
            // In the order of their rank, the highest first.
            List<string> books = r.Sample(_Names, count);
            List<List<PrecedenceRule>> routes = Rules(r, books.Count, _Routes, level);
            List<List<PrecedenceRule>> packings = packing ? Rules(r, books.Count, _Packings, level) : new List<List<PrecedenceRule>>();
            string special = r.Pick(_Customers);
            int lifted = level > 4 ? r.Range(2, count - 1) : -1;

            ToolEnvironment env = new ToolEnvironment();
            CaseDesk.Tool(env, "get_parcel", "Return the record of a parcel.", ToolActionEnum.Read, "db/parcels/{parcel}.json", "parcel", CaseDesk.Text).Fields = new List<string> { "parcel", "content", "weight_kg", "destination", "customer", "value_euros" };
            CaseDesk.Tool(env, "set_route", "Set how a parcel travels.", ToolActionEnum.Update, "db/parcels/{parcel}.json", "parcel", CaseDesk.Text, "route", CaseDesk.Choice(_Routes)).Set = new Dictionary<string, string> { { "route", "{route}" } };
            if (packing) CaseDesk.Tool(env, "set_packing", "Set how a parcel is packed.", ToolActionEnum.Update, "db/parcels/{parcel}.json", "parcel", CaseDesk.Text, "packing", CaseDesk.Choice(_Packings)).Set = new Dictionary<string, string> { { "packing", "{packing}" } };

            List<string> ids = DecisionDesk.Ids(context, "P-", level + 1);
            Dictionary<string, JsonObject> after = new Dictionary<string, JsonObject>();
            List<ToolCallPlan> plan = new List<ToolCallPlan>();
            List<ToolCallPlan> sets = new List<ToolCallPlan>();
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                JsonObject parcel = new JsonObject();
                // The books take turns in having the last word, and a book below says something else each time.
                for (int tries = 0; tries < 400; tries++)
                {
                    parcel = new JsonObject { ["parcel"] = id, ["content"] = r.Pick(_Contents), ["weight_kg"] = r.Range(1, 60), ["destination"] = r.Pick(_Places), ["customer"] = i == 0 && level > 4 ? special : r.Pick(_Customers), ["value_euros"] = 10 * r.Range(2, 200) };
                    List<int> order = Order(count, lifted, parcel, special);
                    int winner = Winner(routes, order, parcel);
                    if (winner != order[i % (count - 1)] && tries < 300) continue;
                    string said = Say(routes[winner], parcel)!;
                    if (order.SkipWhile(b => b != winner).Skip(1).Select(b => Say(routes[b], parcel)).Any(s => s != null && s != said)) break;
                }
                List<int> rank = Order(count, lifted, parcel, special);
                JsonObject end = new JsonObject { ["route"] = Say(routes[Winner(routes, rank, parcel)], parcel) };
                plan.Add(AgentKit.Call(0, "get_parcel", AgentKit.Args("parcel", id)));
                sets.Add(AgentKit.Call(1, "set_route", AgentKit.Args("parcel", id, "route", end["route"]!.GetValue<string>())));
                if (packing)
                {
                    end["packing"] = Say(packings[Winner(packings, rank, parcel)], parcel);
                    sets.Add(AgentKit.Call(1, "set_packing", AgentKit.Args("parcel", id, "packing", end["packing"]!.GetValue<string>())));
                }
                string path = "db/parcels/" + id + ".json";
                env.Files[path] = ToolsKit.Json(parcel);
                after[path] = end;
            }
            plan.AddRange(sets);

            StringBuilder sb = new StringBuilder("You work at the shipping desk of a parcel company. Use the tools to read and change the records. The tools do not check any rules.");
            sb.Append("\n\nThese are the rules. In one book, the first rule that fits a parcel counts for its route").Append(packing ? ", and the first one that fits counts for its packing." : ".");
            foreach (int b in r.Shuffle(Enumerable.Range(0, count)))
            {
                List<string> lines = routes[b].Select(x => Who(x) + " go by " + x.Result + ".").ToList();
                if (packing) lines.AddRange(packings[b].Select(x => Who(x) + " are packed in a " + x.Result + "."));
                sb.Append("\n\n").Append(books[b]).Append(CaseDesk.Numbered(lines));
            }
            sb.Append("\n\nWhen books contradict each other, the one that ranks higher counts. When a book says nothing about the route ").Append(packing ? "or the packing of a parcel, the next one counts for it. " : "of a parcel, the next one counts. ");
            sb.Append(String.Join(" ", r.Shuffle(Enumerable.Range(0, count - 1)).Select(b => "The " + books[b] + " " + (books[b].EndsWith('s') ? "rank" : "ranks") + " above the " + books[b + 1] + ".")));
            if (lifted > 0) sb.Append(" There is one exception: for parcels of ").Append(special).Append(" the ").Append(books[lifted]).Append(books[lifted].EndsWith('s') ? " rank" : " ranks").Append(" above all other books.");
            string user = "Please set the route" + (packing ? " and the packing" : "") + " of the parcels " + String.Join(", ", ids) + ".";
            TurnScript turn = AgentKit.Turn(user, "All parcels are set:\n" + String.Join("\n", after.Select((a, n) => "- " + ids[n] + ": " + String.Join(", ", a.Value.Select(v => v.Value!.GetValue<string>())))), plan);
            CaseInstance c = CaseDesk.Finish(context, level, sb.ToString(), new List<TurnScript> { turn }, env);
            DecisionDesk.Files(c, "parcels", after, 3);
            DecisionDesk.Only(c, after.Keys);
            return c;
        }

        private static string Who(PrecedenceRule rule)
        {
            return rule.Field.Length < 1 ? "All parcels" : "Parcels " + rule.Who;
        }

        private static List<int> Order(int count, int lifted, JsonObject parcel, string special)
        {
            List<int> ret = Enumerable.Range(0, count).ToList();
            if (lifted > 0 && parcel["customer"]!.GetValue<string>() == special)
            {
                ret.Remove(lifted);
                ret.Insert(0, lifted);
            }
            return ret;
        }

        private static int Winner(List<List<PrecedenceRule>> books, List<int> order, JsonObject parcel)
        {
            return order.First(b => Say(books[b], parcel) != null);
        }

        private static string? Say(List<PrecedenceRule> book, JsonObject parcel)
        {
            return book.FirstOrDefault(x => x.Fits(parcel))?.Result;
        }

        // Two or three rules for each book, and the lowest one ends with a rule about all parcels.
        private static List<List<PrecedenceRule>> Rules(SeededRandom r, int books, string[] results, int level)
        {
            List<List<PrecedenceRule>> ret = new List<List<PrecedenceRule>>();
            for (int b = 0; b < books; b++)
            {
                List<PrecedenceRule> rules = new List<PrecedenceRule>();
                foreach (int kind in r.Sample(new int[] { 0, 1, 2, 3, 4 }, level < 3 ? 1 : 2)) rules.Add(Rule(r, kind, results));
                if (b == books - 1) rules.Add(new PrecedenceRule("", null, "", r.Pick(results)));
                ret.Add(rules);
            }
            return ret;
        }

        private static PrecedenceRule Rule(SeededRandom r, int kind, string[] results)
        {
            string result = r.Pick(results);
            string word;
            int number;
            switch (kind)
            {
                case 0:
                    word = r.Pick(_Contents);
                    return new PrecedenceRule("content", word, "with " + word, result);
                case 1:
                    word = r.Pick(_Places);
                    return new PrecedenceRule("destination", word, "to " + word, result);
                case 2:
                    word = r.Pick(_Customers);
                    return new PrecedenceRule("customer", word, "of " + word, result);
                case 3:
                    number = 5 * r.Range(3, 8);
                    return new PrecedenceRule("weight_kg", number, "that weigh more than " + AgentKit.N(number) + " kg", result);
                default:
                    number = 100 * r.Range(4, 12);
                    return new PrecedenceRule("value_euros", number, "worth more than " + AgentKit.N(number) + " euros", result);
            }
        }
    }
}

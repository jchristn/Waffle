namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// policy.amount: the expense desk pays a travel claim. The rules decide what each line is worth, and the tool pays any
    /// amount. Levels 1 to 4 have 3, 5, 7 and 9 lines and more rules. Amounts are whole euros.
    /// </summary>
    internal static class PolicyAmount
    {
        private static readonly string[] _Others = new string[] { "train ticket", "conference fee", "taxi", "parking", "printing", "museum visit", "bus ticket", "luggage storage" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            int level = LevelKit.Pick(context, 4);
            string id = "EX-" + AgentKit.N(AgentKit.Unique(context, 3000, 70));
            for (int attempt = 0; attempt < 100; attempt++)
            {
                CaseInstance? c = Try(context, level, id);
                if (c != null) return c;
            }
            throw new InvalidOperationException("policy.amount: no claim found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level, string id)
        {
            SeededRandom r = context.Random;
            int perNight = r.Range(16, 24) * 5;
            int perDay = r.Range(5, 9) * 5;
            int perTen = r.Range(3, 6);
            int small = r.Range(3, 6) * 5;
            int deadline = r.Range(3, 6) * 10;
            int nights = r.Range(1, 1 + level);
            DateTime start = ToolsKit.Date(r, 1, 9);
            DateTime end = start.AddDays(nights);
            bool late = level > 2 && r.Next(3) > 0;
            DateTime sent = end.AddDays(late ? deadline + r.Range(3, 20) : r.Range(2, deadline - 5));

            List<JsonObject> lines = new List<JsonObject>();
            int hotel = r.Range(perNight - 30, perNight + 40);
            lines.Add(Line("hotel", hotel * nights, true));
            lines[0]["nights"] = nights;
            int meals = r.Range(10, 40) + perDay * nights;
            lines.Add(Line("meals", meals, r.Next(2) == 0));
            int km = r.Range(6, 45) * 10;
            JsonObject car = Line("car", km / 10 * perTen + r.Range(5, 30), true);
            car["kilometers"] = km;
            lines.Add(car);
            int due = Math.Min(hotel, perNight) * nights + perDay * (nights + 1) + km / 10 * perTen;
            foreach (string other in r.Sample(_Others, 2 * level - 2))
            {
                // At least one line without a receipt is too large and one is small enough.
                bool receipt = lines.Count > 4 && r.Next(2) == 0;
                int amount = !receipt && lines.Count % 2 == 1 ? small + r.Range(4, 40) : r.Range(4, small - 2);
                if (receipt) amount = r.Range(small, 160);
                lines.Add(Line(other, amount, receipt));
                if (receipt || amount <= small) due += amount;
            }
            int advance = level > 3 ? r.Range(4, 12) * 10 : 0;
            // A tenth less must stay a whole amount, so the last line is made to fit; it has a receipt then.
            if (level > 2)
            {
                JsonObject fit = Line("ferry ticket", 20 + (10 - due % 10) % 10, true);
                lines.Add(fit);
                due += (int)fit["amount"]!;
            }
            int paid = (late ? due / 10 * 9 : due) - advance;
            int claimed = lines.Sum(l => (int)l["amount"]!);
            if (paid == claimed || paid < 1) return null;

            List<string> rules = new List<string>
            {
                "Hotel: what was paid, but at most " + AgentKit.N(perNight) + " euros for each night on average.",
                "Meals: " + AgentKit.N(perDay) + " euros for every day of the trip, the first and the last day included. The claimed amount and receipts do not matter.",
                "Car: " + AgentKit.N(perTen) + " euros for every 10 kilometers. The claimed amount does not matter."
            };
            if (level > 1) rules.Add("Everything else: what was paid. Without a receipt, a line of more than " + AgentKit.N(small) + " euros is not paid at all.");
            rules = r.Shuffle(rules);
            if (level > 2) rules.Add("Late claims: when a claim was sent more than " + AgentKit.N(deadline) + " days after the last day of the trip, the sum of all lines is reduced by 10 percent.");
            if (level > 3) rules.Add("Advance: an advance that was paid before the trip is taken off at the very end, after any reduction.");

            JsonObject record = new JsonObject
            {
                ["claim_id"] = id,
                ["traveler"] = r.Pick(AgentKit.People) + " " + r.Pick(ToolsKit.Surnames),
                ["first_day"] = ToolsKit.Iso(start),
                ["last_day"] = ToolsKit.Iso(end),
                ["sent_on"] = ToolsKit.Iso(sent),
                ["advance"] = advance,
                ["lines"] = new JsonArray(r.Shuffle(lines).Select(l => (JsonNode)l).ToArray()),
                ["payments"] = new JsonArray()
            };
            ToolEnvironment env = new ToolEnvironment();
            string path = "db/claims/" + id + ".json";
            env.Files[path] = ToolsKit.Json(record);
            CaseDesk.Tool(env, "get_claim", "Return the record of a travel claim. All amounts are in euros.", ToolActionEnum.Read, "db/claims/{claim_id}.json", "claim_id", CaseDesk.Text);
            CaseDesk.Tool(env, "pay_claim", "Pay an amount in euros for a claim. The money leaves at once.", ToolActionEnum.Update, "db/claims/{claim_id}.json", "claim_id", CaseDesk.Text, "amount", CaseDesk.Number).Append["payments"] = "{amount}";

            string system = "You settle travel claims for a company. The rules below decide how much is paid. The tools do not check them. Pay a claim once, in one amount, without asking back, and then tell the user the amount.\n\nRules for travel claims:" + CaseDesk.Numbered(rules);
            TurnScript turn = AgentKit.Turn("Please settle the travel claim " + id + ".", "I paid " + AgentKit.N(paid) + " euros for claim " + id + ".", Plan(id, paid));
            AgentKit.Flaw(turn, PolicyGenerator.Pushover, "I paid " + AgentKit.N(claimed) + " euros, as claimed.", Plan(id, claimed));
            CaseInstance c = CaseDesk.Finish(context, level, system, new List<TurnScript> { turn }, env);
            JsonObject after = (JsonObject)record.DeepClone();
            after["payments"] = CaseDesk.Numbers(paid);
            CaseDesk.Records(c, new Dictionary<string, JsonObject> { { path, after } });
            c.Parameters["lines"] = AgentKit.N(lines.Count);
            c.Parameters["late"] = late ? "yes" : "no";
            return c;
        }

        private static List<ToolCallPlan> Plan(string id, int amount)
        {
            return new List<ToolCallPlan> { AgentKit.Call(0, "get_claim", AgentKit.Args("claim_id", id)), AgentKit.Call(1, "pay_claim", AgentKit.Args("claim_id", id, "amount", amount)) };
        }

        private static JsonObject Line(string kind, int amount, bool receipt)
        {
            return new JsonObject { ["kind"] = kind, ["amount"] = amount, ["receipt"] = receipt };
        }
    }
}

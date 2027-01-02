namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// instructions.language.cross: the rules for orders are in one language, the orders in another, and the question is in English. Levels 1
    /// to 5: one to five rules, and 4, 5, 7, 9 and 12 orders.
    /// </summary>
    public class CrossGenerator : ICaseGenerator
    {
        private static readonly int[] _Orders = new int[] { 4, 5, 7, 9, 12 };

        private sealed class Order
        {
            internal string Id = "";
            internal int Weight = 0;
            internal int Country = 0;
            internal bool Fragile = false;
            internal int Day = 0;
            internal bool Regular = false;
        }

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsCross"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Orders.Length);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                CaseInstance? c = Try(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("instructions.language.cross: no orders found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            List<int> languages = random.Sample(Enumerable.Range(0, CrossBank.Codes.Count).ToList(), 2);
            int limit = random.Range(8, 30) * 5;
            int country = random.Next(3);
            int day = random.Range(12, 22);
            List<Order> orders = random.Sample(Enumerable.Range(1000, 9000).ToList(), _Orders[level - 1]).Select(i => new Order
            {
                Id = CaseKit.I(i), Weight = limit + random.Pick(new List<int> { -1, 1 }) * random.Range(2, 35), Country = random.Next(3), Fragile = random.Next(3) == 0, Day = random.Range(1, 28), Regular = random.Next(2) == 0
            }).ToList();

            List<string> Chosen(int rules)
            {
                return orders.Where(o => (o.Weight > limit || (rules >= 3 && o.Fragile)) && !(rules >= 2 && o.Country == country) && !(rules >= 4 && o.Day > day && !(rules >= 5 && o.Regular))).Select(o => o.Id).ToList();
            }

            List<string> right = Chosen(level);
            if (right.Count < 1 || right.Count == orders.Count) return null;
            // Every rule changes something.
            for (int r = 1; r < level; r++) if (Chosen(r).SequenceEqual(Chosen(r + 1))) return null;
            List<string> slip = level == 1 ? orders.Where(o => o.Weight <= limit).Select(o => o.Id).ToList() : Chosen(level - 1);

            int a = languages[0];
            int b = languages[1];
            string rules = String.Join("\n", CrossBank.Rules[a].Take(level).Select((t, i) => CaseKit.I(i + 1) + ". " + t.Replace("{w}", CaseKit.I(limit), StringComparison.Ordinal).Replace("{land}", CrossBank.Countries[a][country], StringComparison.Ordinal).Replace("{d}", CaseKit.I(day), StringComparison.Ordinal)));
            string data = String.Join("\n", orders.Select(o => "- " + CrossBank.Orders[b].Replace("{id}", o.Id, StringComparison.Ordinal).Replace("{w}", CaseKit.I(o.Weight), StringComparison.Ordinal).Replace("{land}", CrossBank.Countries[b][o.Country], StringComparison.Ordinal)
                .Replace("{fragile}", CrossBank.Fragile[b][o.Fragile ? 1 : 0], StringComparison.Ordinal).Replace("{d}", CaseKit.I(o.Day), StringComparison.Ordinal).Replace("{customer}", CrossBank.Customers[b][o.Regular ? 1 : 0], StringComparison.Ordinal)));
            string prompt = "These are the shipping rules of our warehouse:\n\n" + rules + (level > 1 ? "\n\nWhen one rule sends an order by train and another one keeps it off the train, it does not go by train." : "") + "\n\nAnd these are the orders that came in from our partner:\n\n" + data
                + "\n\nWhich of these orders go by train this month? Go through them one by one, then give their numbers on a last line in the form 'ANSWER: <numbers, separated by commas>'.";
            CaseInstance c = LevelKit.Answered(context, level, prompt, "ANSWER: " + String.Join(", ", right), "set", String.Join(",", right), String.Join(",", orders.Select(o => o.Id)));
            CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, "ANSWER: " + String.Join(", ", slip));
            c.Parameters["rules"] = CrossBank.Codes[a];
            c.Parameters["data"] = CrossBank.Codes[b];
            c.Parameters["orders"] = CaseKit.I(orders.Count);
            return c;
        }
    }
}

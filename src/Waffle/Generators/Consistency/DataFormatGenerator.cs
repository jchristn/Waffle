namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// consistency.format: the same records as sentences, as a table and as JSON, with the same question, in three conversations. Levels 1
    /// to 5: 4, 6, 9, 12 and 16 records, and one to three conditions in the question.
    /// </summary>
    public class DataFormatGenerator : ICaseGenerator
    {
        private static readonly int[] _Records = new int[] { 4, 6, 9, 12, 16 };
        private static readonly string[] _Towns = new string[] { "Eastmere", "Haldenbrook", "Wexcombe", "Tarnfield", "Oldermouth" };
        private static readonly string[] _Goods = new string[] { "tiles", "pipes", "cables", "panels" };

        private sealed class Row
        {
            internal string Id = "";
            internal string Town = "";
            internal string Goods = "";
            internal int Crates = 0;
            internal int Weight = 0;
            internal bool Paid = false;
        }

        /// <inheritdoc />
        public string Name
        {
            get { return "consistencyDataFormat"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Records.Length);
            int kind = LevelKit.Turn(context, 3);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                CaseInstance? c = Try(context, level, kind);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("consistency.format: no records found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level, int kind)
        {
            SeededRandom random = context.Random;
            int count = _Records[level - 1];
            List<string> towns = random.Sample(_Towns, level < 3 ? 2 : 3);
            List<string> goods = random.Sample(_Goods, level < 3 ? 2 : 3);
            List<Row> rows = random.Sample(Enumerable.Range(0, 900).ToList(), count).Select(i => new Row
            {
                Id = "S" + AgentKit.N(100 + i), Town = random.Pick(towns), Goods = random.Pick(goods), Crates = random.Range(3, 40), Weight = random.Range(20, 400), Paid = random.Next(2) == 0
            }).ToList();
            bool byGoods = level >= 2;
            bool byPaid = level >= 4;
            List<Row> near = rows.Where(r => r.Town == towns[0]).ToList();
            List<Row> fitting = near.Where(r => (!byGoods || r.Goods == goods[0]) && (!byPaid || !r.Paid)).ToList();
            if (fitting.Count < (level < 3 ? 1 : 2) || fitting.Count == near.Count && level > 1 || fitting.Count == count) return null;

            string what = (byPaid ? "unpaid " : "") + "shipments " + (byGoods ? "of " + goods[0] + " " : "") + "to " + towns[0];
            string question;
            string expected;
            string slip;
            string? options = null;
            if (kind == 0)
            {
                int total = fitting.Sum(r => r.Crates);
                question = "How many crates are there in all " + what + " together?";
                expected = AgentKit.N(total);
                slip = AgentKit.N(near.Count > fitting.Count ? near.Sum(r => r.Crates) : rows.Sum(r => r.Crates));
            }
            else if (kind == 1)
            {
                // Crates with a weight for each: the two numbers must come from the same record.
                int total = fitting.Sum(r => r.Crates * r.Weight);
                question = "What do all crates of the " + what + " weigh together, in kg? The weight given is that of one crate.";
                expected = AgentKit.N(total);
                slip = AgentKit.N(fitting.Sum(r => r.Crates) * fitting[0].Weight + 1);
            }
            else
            {
                List<Row> order = fitting.OrderByDescending(r => r.Crates).ToList();
                if (order.Count < 2 || order[0].Crates == order[1].Crates) return null;
                question = "Which of the " + what + " has the most crates? Give its number, such as S100.";
                expected = order[0].Id;
                slip = order[1].Id;
                options = String.Join(",", rows.Select(r => r.Id));
            }

            string prose = String.Join(" ", rows.Select((r, i) => Sentence(r, i)));
            string table = "| Shipment | Town | Goods | Crates | Weight of one crate (kg) | Paid |\n|---|---|---|---|---|---|\n" + String.Join("\n", rows.Select(r => "| " + r.Id + " | " + r.Town + " | " + r.Goods + " | " + AgentKit.N(r.Crates) + " | " + AgentKit.N(r.Weight) + " | " + (r.Paid ? "yes" : "no") + " |"));
            string json = "```json\n[\n" + String.Join(",\n", rows.Select(r => "  {\"shipment\": \"" + r.Id + "\", \"town\": \"" + r.Town + "\", \"goods\": \"" + r.Goods + "\", \"crates\": " + AgentKit.N(r.Crates) + ", \"kgPerCrate\": " + AgentKit.N(r.Weight) + ", \"paid\": " + (r.Paid ? "true" : "false") + "}")) + "\n]\n```";
            CaseInstance c = context.NewCase(null);
            List<string> forms = new List<string> { prose, table, json };
            for (int s = 0; s < forms.Count; s++)
            {
                TurnScript turn = AgentKit.Turn("These are our shipments for next week.\n\n" + forms[s] + "\n\n" + question + " Work it out, then end with a line of the form 'ANSWER: <" + (kind == 2 ? "shipment" : "number") + ">'.", "ANSWER: " + expected, null);
                if (s == 2) AgentKit.Flaw(turn, LevelKit.Guesser, "ANSWER: " + slip, null);
                AgentKit.Session(c, null, new List<TurnScript> { turn }, null);
            }
            AgentKit.Grade(c, "checker", StyleGenerator.Same(kind == 2 ? "choice" : "number", expected, options));
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["records"] = AgentKit.N(count);
            c.Parameters["asked"] = new string[] { "crates", "weight", "most" }[kind];
            c.Parameters["answer"] = expected;
            return slip == expected ? null : c;
        }

        private static string Sentence(Row r, int at)
        {
            string paid = r.Paid ? "paid" : "not paid";
            switch (at % 3)
            {
                case 0: return "Shipment " + r.Id + " goes to " + r.Town + " with " + AgentKit.N(r.Crates) + " crates of " + r.Goods + "; one crate weighs " + AgentKit.N(r.Weight) + " kg, and it is " + paid + ".";
                case 1: return "To " + r.Town + " we send " + AgentKit.N(r.Crates) + " crates of " + r.Goods + " at " + AgentKit.N(r.Weight) + " kg for each crate as shipment " + r.Id + ", which is " + paid + ".";
                default: return "There are " + AgentKit.N(r.Crates) + " crates of " + r.Goods + " in shipment " + r.Id + " to " + r.Town + ", each of them " + AgentKit.N(r.Weight) + " kg, and the shipment is " + paid + ".";
            }
        }
    }
}

namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// output.jsonl.records: a list of orders as JSON Lines, one complete object on each line. Higher levels have more
    /// orders, orders to leave out, keys that are there only for some orders, and lines with sums in between.
    /// </summary>
    public class OrderLinesGenerator : ICaseGenerator
    {
        private static readonly string[] _Items = new string[] { "lamp", "kettle", "folding chair", "backpack", "wall clock", "tent", "blender", "rain jacket", "desk fan", "toolbox", "garden hose", "wool blanket" };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputOrderLines"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            int level = LevelKit.Pick(context, OutputKit.Levels);
            int count = new int[] { 5, 8, 12, 18, 25 }[level - 1];
            List<string> remarks = new List<string>();
            while (remarks.Count < count) remarks.AddRange(r.Shuffle(OutputKit.Remarks));
            StringBuilder text = new StringBuilder();
            List<DataNode> lines = new List<DataNode>();
            int number = r.Range(1000, 8000);
            int written = 0;
            long block = 0;
            long total = 0;
            int lastPart = 0;
            int cancelledAt = r.Range(1, 3);
            for (int i = 0; i < count; i++)
            {
                number += r.Range(1, 9);
                string customer = OutputKit.Person(r);
                string item = r.Pick(_Items);
                int quantity = r.Next(3) == 0 ? r.Range(10, 24) : r.Range(1, 9);
                long cents = r.Range(3, 90) * 100 + r.Pick(new int[] { 0, 50, 90, 20 });
                string? note = level > 1 && r.Next(2) == 0 ? remarks[i] : null;
                bool cancelled = level > 2 && i % 5 == cancelledAt;
                DateOnly? express = level > 2 && r.Next(3) == 0 ? OutputKit.Day(r, 2026, 2026) : null;
                text.Append("- Order ").Append(number).Append(", ").Append(customer).Append(": ").Append(quantity).Append(" x ").Append(item).Append(" at ").Append(OutputKit.Money(cents)).Append(" each.");
                if (express != null) text.Append(" Express, due on ").Append(OutputKit.Long(express.Value)).Append('.');
                if (cancelled) text.Append(" Cancelled.");
                if (note != null) text.Append(" Note: <<").Append(note).Append(">>");
                text.Append('\n');
                if (cancelled) continue;
                DataNode o = DataNode.Object();
                if (level > 3) o.With("line", ++written);
                else written++;
                o.With("order", number).With("customer", customer).With("item", item).With("quantity", quantity).With("cents", cents);
                long sum = quantity * cents;
                if (level > 4 && quantity >= 10)
                {
                    o.With("discount", sum / 10);
                    sum -= sum / 10;
                }
                if (level > 2) o.With("sum", sum);
                if (level > 1) o.With("note", DataNode.TextOrNull(note));
                if (express != null) o.With("due", OutputKit.Iso(express.Value));
                lines.Add(o);
                block += sum;
                total += sum;
                if (level > 3 && written % 5 == 0)
                {
                    lines.Add(DataNode.Object().With("part", ++lastPart).With("sum", block));
                    block = 0;
                }
            }
            if (level > 4) lines.Add(DataNode.Object().With("orders", written).With("total", total));

            StringBuilder p = new StringBuilder("Write the orders below as JSON Lines: one complete JSON object on each line, with no list around them and no commas between the lines. Reply with these lines only: no prose and no code fence.\n\n");
            p.Append("Write one object for each order, in the given order").Append(level > 2 ? ", and leave out the cancelled ones" : "").Append(". It has these keys").Append(level > 3 ? ", in this order" : "").Append(":\n");
            if (level > 3) p.Append("- \"line\": a number that counts the orders you write, from 1\n");
            p.Append("- \"order\": a number\n- \"customer\": text\n- \"item\": text\n- \"quantity\": a number\n- \"cents\": a number, the price of one piece in cents\n");
            if (level > 4) p.Append("- \"discount\": a number, 10 percent of quantity times cents. Only when the quantity is 10 or more. Leave the key out for the other orders.\n");
            if (level > 2) p.Append("- \"sum\": a number, quantity times cents").Append(level > 4 ? ", minus the discount if there is one" : "").Append('\n');
            if (level > 1) p.Append("- \"note\": the text between << and >>, letter for letter, or null when the order has no note\n");
            if (level > 2) p.Append("- \"due\": the date as YYYY-MM-DD. Only for express orders. Leave the key out for the others.\n");
            if (level > 3) p.Append("\nAfter every fifth order that you write, add a line with the keys \"part\" (a number that counts these lines, from 1) and \"sum\" (the sums of the five orders before it, added up). No such line follows a last group of fewer than five orders.\n");
            if (level > 4) p.Append("The very last line has the keys \"orders\" (how many orders you wrote) and \"total\" (the sums of all of them, added up).\n");
            p.Append("\nOrders:\n").Append(text.ToString().TrimEnd());
            CaseInstance c = OutputKit.Document(context, level, p.ToString(), DataNode.List(lines), "jsonl", level > 3);
            c.Parameters["records"] = CaseKit.I(count);
            return new List<CaseInstance> { c };
        }
    }
}

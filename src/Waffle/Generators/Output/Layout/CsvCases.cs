namespace Waffle.Generators.Output.Layout
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Data;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// output.csv.quoting from level 2: another separator, quotes only where they are needed, empty text apart from no
    /// value, cells that hold JSON or CSV, and at the highest level a selection, an order and a sum.
    /// </summary>
    internal static class CsvCases
    {
        private static readonly string[] _Items = new string[] { "lamp", "kettle", "chair", "backpack", "clock", "tent", "blender", "jacket", "ladder", "mirror", "radio", "basket", "fan", "rug", "shelf", "stool" };
        private static readonly string[] _Notes = new string[]
        {
            "Strong, light and easy to carry", "Sold as \"the workhorse\"", "First line\nSecond line", "Red; blue; green", "Plain note", "Called \"quiet\", which it is", "Width 30 | height 40", "\"Best buy\"",
            "Ends with a quote: \"", "One; two\nand \"three\"", "Half price | last pieces", "No commas here", "A, b; c | d", "Ask first"
        };

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = new int[] { 6, 8, 10, 14 }[level - 2];
            char separator = r.Pick(new char[] { ';', '|' });
            List<string> items = r.Sample(_Items, count);
            List<string> notes = r.Sample(_Notes, Math.Min(count, _Notes.Length));
            List<int> prices = r.Sample(Enumerable.Range(5, 190).ToList(), count);
            List<string> header = new List<string> { "item", "note" };
            if (level > 2) header.Add("code");
            if (level > 3) header.Add("data");
            if (level > 4) header.Add("sizes");
            header.Add("price");
            StringBuilder facts = new StringBuilder();
            List<KeyValuePair<int, List<string?>>> rows = new List<KeyValuePair<int, List<string?>>>();
            int start = r.Next(3);
            for (int i = 0; i < count; i++)
            {
                List<string?> row = new List<string?> { items[i], notes[i] };
                facts.Append("Record ").Append(i + 1).Append(":\n  item: ").Append(items[i]).Append("\n  note: <<<").Append(notes[i]).Append(">>>\n");
                if (level > 2)
                {
                    int kind = (i + start) % 3;
                    string? code = kind == 0 ? null : kind == 1 ? "" : "0" + r.Range(100, 999);
                    row.Add(code);
                    facts.Append("  code: ").Append(code == null ? "no value" : code.Length < 1 ? "empty text" : code).Append('\n');
                }
                int stock = r.Range(0, 2) == 0 ? 0 : r.Range(1, 40);
                if (i < 3) stock = i;
                if (level > 3)
                {
                    string color = r.Pick(WordBank.Colors);
                    int weight = r.Range(1, 30);
                    row.Add("{\"color\":\"" + color + "\",\"kg\":" + weight + "}");
                    facts.Append("  color: ").Append(color).Append("\n  weight: ").Append(weight).Append(" kg\n");
                }
                if (level > 4)
                {
                    List<string> sizes = r.Sample(new string[] { "S", "M", "L", "3 m", "2,5 m", "6\"" }, r.Range(1, 3));
                    row.Add(String.Join(",", sizes.Select(DataNode.Cell)));
                    facts.Append("  sizes: ").Append(String.Join(" / ", sizes)).Append("\n  in stock: ").Append(stock).Append('\n');
                }
                row.Add(prices[i] + (level > 3 ? ",95" : ".95"));
                facts.Append("  price: ").Append(prices[i]).Append(".95\n");
                if (level < 5 || stock > 0) rows.Add(new KeyValuePair<int, List<string?>>(prices[i], row));
            }
            if (level > 4)
            {
                rows = rows.OrderByDescending(x => x.Key).ToList();
                long sum = rows.Sum(x => x.Key * 100L + 95);
                List<string?> last = header.ConvertAll<string?>(h => null);
                last[0] = "total";
                last[last.Count - 1] = OutputKit.Money(sum).Replace('.', ',');
                rows.Add(new KeyValuePair<int, List<string?>>(0, last));
            }
            List<List<string?>> all = new List<List<string?>> { header.ConvertAll<string?>(h => h) };
            all.AddRange(rows.Select(x => x.Value));

            string named = separator == ';' ? "a semicolon" : "a vertical bar (|)";
            StringBuilder p = new StringBuilder("Write these records as CSV with ").Append(named).Append(" as the separator instead of the comma. The header row is ").Append(String.Join(separator, header)).Append(".\n\n");
            p.Append("The note is between <<< and >>> and must be kept exactly, including any line break. Apart from the separator, RFC 4180 applies: a field that holds the separator, a double quote or a line break stands in double quotes, and a double quote inside it is doubled.\n");
            if (level > 2) p.Append("Use quotes only where they are needed: a field without the separator, a double quote or a line break has none. There is one exception: a code that is empty text is written as \"\", and a code with no value is written as nothing at all.\n");
            if (level > 3) p.Append("The field data holds a JSON object without any spaces, with the keys color (text) and kg (a number), in this order. Prices have a decimal comma instead of the point.\n");
            if (level > 4) p.Append("The field sizes holds the sizes as one line of ordinary CSV, with commas and without spaces after them: a size that holds a comma or a double quote is quoted in that line too, before the whole field is quoted.\nLeave out the records with nothing in stock. Sort the others by price, the highest first. Add a last row with total in the first field, the sum of the prices above it in the last field, and nothing in the fields between them.\n");
            p.Append("\nReply with the CSV only, no code fence.\n\n").Append(facts.ToString().TrimEnd());

            string reference = String.Join("\n", all.Select(x => String.Join(separator, x.Select(f => Quote(f, separator, level > 2)))));
            CaseInstance c = CaseKit.Single(context, null, null, p.ToString(), reference);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["records"] = CaseKit.I(count);
            string expected = DataNode.List(all.Select(x => DataNode.List(x.Select(DataNode.TextOrNull)))).ToJson(false);
            Dictionary<string, string> args = new Dictionary<string, string>(StringComparer.Ordinal) { { "expected", expected }, { "delimiter", separator.ToString() } };
            if (level > 2) args["quotes"] = "minimal";
            CaseKit.Grader(c, "checker", CaseKit.Checker("roundtrip", "csvRoundTrip", args));
            CaseKit.Grader(c, "constraints", CaseKit.Rule("no-fence", "noCodeFence"));
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, "```csv\n" + String.Join("\n", all.Select(x => String.Join(",", x.Select(f => f ?? "null")))) + "\n```");
            return c;
        }

        private static string Quote(string? field, char separator, bool exact)
        {
            if (field == null) return "";
            if (field.Length < 1) return exact ? "\"\"" : "";
            return field.IndexOfAny(new char[] { separator, '"', '\n' }) < 0 ? field : "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }
    }
}

namespace Waffle.Generators.Output
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output.Layout;
    using Waffle.Generators.Text;

    /// <summary>
    /// output.csv.quoting: write records as CSV where fields contain commas, double quotes and line breaks. Graded by
    /// the csvRoundTrip checker (every field must parse back exactly) and constraints noCodeFence.
    /// </summary>
    public class CsvQuotingGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Items = new List<string> { "lamp", "kettle", "chair", "backpack", "clock", "tent", "blender", "jacket" };

        private static readonly IReadOnlyList<string> _Notes = new List<string>
        {
            "Strong, light and easy to carry",
            "Sold as \"the workhorse\" in the catalog",
            "First line of the note\nSecond line of the note",
            "Comes in red, blue, or green",
            "Plain note with no special characters",
            "Customers call it \"quiet\", which it is"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputCsv"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { CsvCases.Make(context, level) };
            int count = context.Random.Range(3, 5);
            List<string> items = context.Random.Sample(_Items, count);
            List<string> notes = context.Random.Sample(_Notes, count);
            if (!notes.Any(n => n.Contains('"')) ) notes[0] = _Notes[1];
            if (!notes.Any(n => n.Contains('\n'))) notes[count - 1] = _Notes[2];
            List<List<string>> rows = new List<List<string>> { new List<string> { "item", "note", "price" } };
            StringBuilder facts = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                string price = context.Random.Range(5, 199) + ".99";
                rows.Add(new List<string> { items[i], notes[i], price });
                facts.Append("Record ").Append(i + 1).Append(":\n  item: ").Append(items[i]).Append("\n  note: <<<").Append(notes[i]).Append(">>>\n  price: ").Append(price).Append('\n');
            }
            string reference = String.Join("\n", rows.Select(r => String.Join(",", r.Select(Quote))));
            string flaw = "```csv\n" + String.Join("\n", rows.Select(r => String.Join(",", r))) + "\n```";
            string prompt = "Write these records as CSV with the header row item,note,price. The note text is between <<< and >>> (the markers are not part of it) and must be kept exactly, including any line break. "
                + "Quote fields as RFC 4180 requires. Reply with the CSV only, no code fence.\n\n" + facts.ToString().TrimEnd();
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            c.Parameters["records"] = CaseKit.I(count);
            CaseKit.Grader(c, "checker", CaseKit.Checker("roundtrip", "csvRoundTrip", new Dictionary<string, string> { ["expected"] = ToJson(rows) }));
            CaseKit.Grader(c, "constraints", CaseKit.Rule("no-fence", "noCodeFence"));
            CaseKit.Flaw(CaseKit.Turn(c), OutputFlaws.Model, flaw);
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }

        private static string Quote(string field)
        {
            if (field.IndexOfAny(new char[] { ',', '"', '\n', '\r' }) < 0) return field;
            return "\"" + field.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
        }

        private static string ToJson(List<List<string>> rows)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms))
                {
                    w.WriteStartArray();
                    foreach (List<string> r in rows)
                    {
                        w.WriteStartArray();
                        foreach (string f in r) w.WriteStringValue(f);
                        w.WriteEndArray();
                    }
                    w.WriteEndArray();
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}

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
    /// output.escape.nested: a JSON object whose strings hold code, SQL, JSON and CSV, so that every quote, backslash and
    /// line break needs an escape, and at higher levels an escape inside an escape.
    /// </summary>
    public class NestedTextGenerator : ICaseGenerator
    {
        private static readonly string[] _Tables = new string[] { "orders", "parcels", "visits", "readings", "invoices" };
        private static readonly string[] _Columns = new string[] { "status", "region", "label", "category" };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputNestedText"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            int level = LevelKit.Pick(context, OutputKit.Levels);
            int id = r.Range(100, 9999);
            StringBuilder p = new StringBuilder("Return one JSON object with the keys described below. Reply with the JSON only: no prose and no code fence.\n\n");
            StringBuilder blocks = new StringBuilder();
            DataNode root = DataNode.Object().With("id", id);
            p.Append("- \"id\": the number ").Append(id).Append('\n');
            List<string> copied = level < 2 ? new List<string> { r.Pick(new string[] { "script", "query" }) } : level < 4 ? new List<string> { "script", "query", "paths" } : new List<string> { "script", "paths" };
            foreach (string name in copied)
            {
                string block = name == "script" ? Script(r, level) : name == "query" ? Query(r) : Paths(r);
                root.With(name, block);
                p.Append("- \"").Append(name).Append("\": text, the block ").Append(name.ToUpperInvariant()).Append(" letter for letter, with its line breaks and its indentation\n");
                blocks.Append("\n<<<").Append(name.ToUpperInvariant()).Append('\n').Append(block).Append('\n').Append(name.ToUpperInvariant()).Append(">>>\n");
            }
            List<string> remarks = r.Sample(OutputKit.Remarks.Take(10).ToList(), 8);
            if (level > 2)
            {
                string user = OutputKit.Person(r);
                int tries = r.Range(2, 9);
                DataNode request = DataNode.Object().With("user", user).With("tries", tries).With("comment", remarks[0]);
                string details = "";
                if (level > 4)
                {
                    // The third layer: text with JSON inside the text with JSON.
                    request.With("filter", DataNode.HoldsJson(DataNode.Object().With("path", "C:\\in\\" + r.Pick(_Tables)).With("say", "\"" + r.Pick(_Columns) + "\"").With("max", r.Range(10, 99))));
                    DataNode filter = request.Get("filter")!.Get(DataNode.JsonMark)!;
                    details = ", and \"filter\", which is text again: it holds the JSON of an object with \"path\" (text: " + filter.Get("path")!.Value + "), \"say\" (text, with the quotation marks: " + filter.Get("say")!.Value + ") and \"max\" (the number " + filter.Get("max")!.Value + ")";
                }
                root.With("body", DataNode.HoldsJson(request));
                p.Append("- \"body\": text that holds the JSON of an object, not the object itself. That object has \"user\" (text: ").Append(user).Append("), \"tries\" (the number ").Append(tries).Append("), \"comment\" (text: the block COMMENT)").Append(details).Append('\n');
                blocks.Append("\n<<<COMMENT\n").Append(remarks[0]).Append("\nCOMMENT>>>\n");
            }
            if (level > 3)
            {
                int count = level + r.Next(2);
                List<DataNode> rows = new List<DataNode> { DataNode.Texts(level > 4 ? new string[] { "no", "remark", "data" } : new string[] { "no", "remark" }) };
                StringBuilder list = new StringBuilder();
                for (int i = 1; i <= count; i++)
                {
                    string remark = remarks[i % remarks.Count];
                    DataNode row = DataNode.List(new DataNode[] { DataNode.Text(CaseKit.I(i)), DataNode.Text(remark) });
                    if (level > 4) row.Items.Add(DataNode.HoldsJson(DataNode.Object().With("no", i).With("remark", remark)));
                    rows.Add(row);
                    list.Append(remark).Append('\n');
                }
                root.With("table", DataNode.Object().With(DataNode.CsvMark, DataNode.List(rows)));
                p.Append("- \"table\": text that holds CSV as RFC 4180 describes it, with commas and one record on each line. The header is ").Append(level > 4 ? "no,remark,data" : "no,remark")
                    .Append(". It has one record for each line of the block REMARKS: the number of the line, from 1, and the line itself").Append(level > 4 ? ", and in \"data\" the JSON of an object with the same two values, \"no\" as a number and \"remark\" as text" : "").Append('\n');
                blocks.Append("\n<<<REMARKS\n").Append(list).Append("REMARKS>>>\n");
            }
            p.Append("\nThe blocks stand between <<<NAME and NAME>>>. These two lines are not part of them, and neither is the line break before the last one. Do not add other keys.\n").Append(blocks);
            return new List<CaseInstance> { OutputKit.Document(context, level, p.ToString().TrimEnd(), root, "json", false) };
        }

        private static string Script(SeededRandom r, int level)
        {
            string table = r.Pick(_Tables);
            StringBuilder s = new StringBuilder("def load(path):\n    \"\"\"Read " + table + ".\"\"\"\n");
            s.Append("    with open(path + \"\\\\").Append(table).Append(".txt\") as f:\n        rows = f.read().split(\"\\n\")\n");
            if (level > 1) s.Append("    print(f\"{len(rows)} rows\\t\\\"ok\\\"\")\n");
            if (level > 2) s.Append("    return [re.sub(r\"\\s+\\\\\", '\"', row) for row in rows[").Append(r.Range(1, 9)).Append(":]]");
            else s.Append("    return rows[").Append(r.Range(1, 99)).Append(":]");
            return s.ToString();
        }

        private static string Query(SeededRandom r)
        {
            string column = r.Pick(_Columns);
            return "SELECT \"" + column + "\", COUNT(*)\nFROM " + r.Pick(_Tables) + "\nWHERE " + column + " LIKE '%\\_" + r.Range(10, 99) + "' ESCAPE '\\'\n  AND note <> 'don''t \"ship\"'\nGROUP BY \"" + column + "\";";
        }

        private static string Paths(SeededRandom r)
        {
            return "C:\\new\\" + r.Pick(_Tables) + "\\" + r.Range(10, 99) + "\n\\\\store\\backup\\\n\"D:\\my files\\temp\"\n^\\d{" + r.Range(2, 6) + "}\\\\[a-z]+\\.csv$";
        }
    }
}

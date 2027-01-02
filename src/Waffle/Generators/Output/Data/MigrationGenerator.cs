namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// output.transform.schema: records in version 1 of a schema become version 2 by numbered rules: split and joined
    /// keys, changed types, defaults for keys that are missing but not for null, and at higher levels rules that depend on
    /// the record and references between records. Every second case of a level asks for YAML.
    /// </summary>
    public class MigrationGenerator : ICaseGenerator
    {
        private static readonly string[] _Cities = new string[] { "Lisbon", "Oslo", "Denver", "Osaka", "Nairobi", "Lima", "Perth", "Dublin" };
        private static readonly string[] _Streets = new string[] { "Mill Road", "Harbor Street", "North Lane", "Station Way", "Orchard Close" };
        private static readonly string[] _Tags = new string[] { "new", "late payer", "no", "wholesale", "2024", "vip", "on hold", "export" };
        private static readonly string[] _Firms = new string[] { "Norwood Supplies", "Halden Foods", "Brightline Ltd", "Oakwell Tools" };
        private static readonly string[] _Grades = new string[] { "basic", "silver", "gold" };
        private static readonly string[] _Strays = new string[] { "fax", "newsletter", "locker" };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputMigration"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            int level = LevelKit.Pick(context, OutputKit.Levels);
            bool yaml = LevelKit.Turn(context, 2) == 1;
            int count = new int[] { 3, 4, 5, 6, 8 }[level - 1];
            List<int> ids = r.Sample(Enumerable.Range(10, 980).ToList(), count);
            List<DataNode> old = new List<DataNode>();
            int start = r.Next(6);
            for (int i = 0; i < count; i++)
            {
                DataNode o = DataNode.Object().With("id", ids[i]);
                bool firm = level > 3 && (i + start) % 3 == 0;
                if (level > 3) o.With("type", firm ? "company" : "person");
                o.With("name", firm ? r.Pick(_Firms) : OutputKit.Person(r)).With("active", r.Next(2) == 0 ? "yes" : "no");
                // The key is there with a number, there with null, or not there.
                int phone = (i + start) % 3;
                if (phone < 2) o.With("phone", phone == 0 ? DataNode.Nothing() : DataNode.Text("0" + r.Range(20, 99) + " " + r.Range(1000, 9999)));
                if (level > 1)
                {
                    o.With("tags", String.Join(";", r.Sample(_Tags, r.Range(0, 3)))).With("credit", OutputKit.Money(r.Range(0, 9000) * 5));
                }
                if (level > 2)
                {
                    o.With("joined", OutputKit.Day(r, 2014, 2025).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture));
                    o.With("street", r.Pick(_Streets) + " " + r.Range(1, 90)).With("zip", r.Range(0, 1) == 0 ? r.Range(210, 9990) : r.Range(10000, 99000)).With("city", r.Pick(_Cities));
                }
                if (level > 3)
                {
                    if (firm || r.Next(3) == 0) o.With("vat", firm && r.Next(3) == 0 ? DataNode.Nothing() : DataNode.Text("GB" + r.Range(1000, 9999)));
                    foreach (string stray in _Strays) if (r.Next(4) == 0) o.With(stray, r.Next(2) == 0 ? DataNode.Text(r.Range(10, 99) + "") : DataNode.Bool(r.Next(2) == 0));
                }
                if (level > 4)
                {
                    int grade = r.Range(-1, 4);
                    if (grade >= 0) o.With("level", grade);
                    o.With("referredBy", i == 0 ? DataNode.Nothing() : DataNode.Number(ids[r.Next(i)]));
                    if (i % 4 == start % 4) o.With("deleted", DataNode.Bool(true));
                    else if (r.Next(3) == 0) o.With("deleted", DataNode.Bool(false));
                }
                old.Add(o);
            }

            List<string> rules = new List<string>();
            if (level > 4) rules.Add("Leave out every record with \"deleted\": true. The other records keep their order, and the key \"deleted\" is gone in version 2.");
            rules.Add("\"id\" stays as it is.");
            if (level > 3) rules.Add("\"type\" is gone. A person gets \"first\" and \"last\", the two words of \"name\". A company gets \"company\" instead, the whole \"name\".");
            else rules.Add("\"name\" becomes \"first\" and \"last\", its two words.");
            rules.Add("\"active\" becomes \"enabled\": true for \"yes\" and false for \"no\".");
            rules.Add("\"phone\" stays as it is, also when it is null. A record without the key gets \"phone\" with the text \"none\".");
            if (level > 1)
            {
                rules.Add("\"tags\" becomes a list of text. It was split by semicolons. Empty text becomes an empty list.");
                rules.Add("\"credit\" becomes \"creditCents\", a number: \"12.50\" becomes 1250.");
            }
            if (level > 2)
            {
                rules.Add("\"joined\" was day.month.year and becomes year-month-day, as text: \"03.11.2024\" becomes \"2024-11-03\".");
                rules.Add("\"street\", \"zip\" and \"city\" move into an object \"address\" with the keys \"street\", \"postcode\" and \"city\". \"postcode\" is text with five digits, filled up with zeros on the left.");
            }
            if (level > 3)
            {
                rules.Add("\"vat\" stays as it is for a company, also when it is null. For a person it is gone.");
                rules.Add("Keys of version 1 that no rule names move unchanged into an object \"extra\". A record without such keys gets no \"extra\".");
            }
            if (level > 4)
            {
                rules.Add("\"level\" becomes \"grade\": 0 is \"basic\", 1 is \"silver\" and 2 is \"gold\". Any other number stays a number. A record without \"level\" gets \"basic\".");
                rules.Add("\"referredBy\" holds the \"id\" of another record. It becomes the \"name\" which that record had in version 1. It is null when it was null, or when the record it points to is left out.");
            }

            List<DataNode> made = old.Where(o => o.Get("deleted")?.Value != "true").Select(o => Move(o, old, level)).ToList();
            StringBuilder p = new StringBuilder("Move the records below from version 1 to version 2 of their schema. Version 2 is a list of objects");
            p.Append(yaml ? " in YAML. Reply with the YAML only: no prose and no code fence.\n\n" : " in JSON. Reply with the JSON only: no prose and no code fence.\n\n");
            p.Append("Rules:\n").Append(String.Join("\n", rules.Select((x, i) => (i + 1) + ". " + x))).Append("\n\nThe order of the keys does not matter. Do not add other keys.\n");
            if (yaml) p.Append('\n').Append(YamlGenerator.Rules).Append('\n');
            p.Append("\nVersion 1:\n").Append(DataNode.List(old).ToJson(true));
            CaseInstance c = OutputKit.Document(context, level, p.ToString(), DataNode.List(made), yaml ? "yaml" : "json", false);
            return new List<CaseInstance> { c };
        }

        private static DataNode Move(DataNode o, List<DataNode> all, int level)
        {
            DataNode ret = DataNode.Object().With("id", o.Get("id")!);
            bool firm = o.Get("type")?.Value == "company";
            string name = o.Get("name")!.Value;
            if (firm) ret.With("company", name);
            else ret.With("first", name.Split(' ')[0]).With("last", name.Split(' ')[1]);
            ret.With("enabled", DataNode.Bool(o.Get("active")!.Value == "yes")).With("phone", o.Get("phone") ?? DataNode.Text("none"));
            if (level > 1)
            {
                ret.With("tags", DataNode.Texts(o.Get("tags")!.Value.Split(';', StringSplitOptions.RemoveEmptyEntries)));
                ret.With("creditCents", Int64.Parse(o.Get("credit")!.Value.Replace(".", "", StringComparison.Ordinal), CultureInfo.InvariantCulture));
            }
            if (level > 2)
            {
                ret.With("joined", OutputKit.Iso(DateOnly.ParseExact(o.Get("joined")!.Value, "dd.MM.yyyy", CultureInfo.InvariantCulture)));
                ret.With("address", DataNode.Object().With("street", o.Get("street")!).With("postcode", o.Get("zip")!.Value.PadLeft(5, '0')).With("city", o.Get("city")!));
            }
            if (firm) ret.With("vat", o.Get("vat")!);
            DataNode extra = DataNode.Object();
            foreach (KeyValuePair<string, DataNode> m in o.Members) if (Array.IndexOf(_Strays, m.Key) >= 0) extra.With(m.Key, m.Value);
            if (extra.Members.Count > 0) ret.With("extra", extra);
            if (level > 4)
            {
                DataNode? grade = o.Get("level");
                int n = grade == null ? 0 : Int32.Parse(grade.Value, CultureInfo.InvariantCulture);
                ret.With("grade", n < _Grades.Length ? DataNode.Text(_Grades[n]) : grade!);
                DataNode? from = all.FirstOrDefault(x => x.Get("id")!.Value == o.Get("referredBy")!.Value);
                ret.With("referredBy", from == null || from.Get("deleted")?.Value == "true" ? DataNode.Nothing() : from.Get("name")!);
            }
            return ret;
        }
    }
}

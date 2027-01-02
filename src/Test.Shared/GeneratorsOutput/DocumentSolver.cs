namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Generators.Output.Data;

    /// <summary>
    /// Works out the documents that the output templates ask for from the text of the prompts alone.
    /// </summary>
    internal static class DocumentSolver
    {
        internal static DataNode Solve(string id, string prompt)
        {
            switch (id)
            {
                case "output.json.schema": return Register(prompt);
                case "output.json.bare": return Towns(prompt);
                case "output.jsonl.records": return Orders(prompt);
                case "output.yaml.strict": return Settings(prompt);
                case "output.escape.nested": return Nested(prompt);
                case "output.transform.schema": return Moved(prompt);
                default: throw new ArgumentException("No solver for " + id, nameof(id));
            }
        }

        private static DataNode Register(string prompt)
        {
            string body = prompt.Split("\nRegister:\n")[1];
            string[] parts = body.Split("\n\nCorrections:\n");
            List<DataNode> entries = new List<DataNode>();
            bool asksReplace = prompt.Contains("- \"replaceBy\"", StringComparison.Ordinal);
            bool asksRepair = prompt.Contains("- \"repair\"", StringComparison.Ordinal);
            foreach (string line in parts[0].Split('\n'))
            {
                string[] head = OutputCases.Groups(line, @"^- (Device|Licence|Vehicle|Room) ([A-Za-z]{2}[ -]\d+): (.*)$");
                string tag = Tag(head[1]);
                string rest = head[2];
                DataNode note = DataNode.Nothing();
                int mark = rest.IndexOf(" Note: <<", StringComparison.Ordinal);
                if (mark >= 0)
                {
                    note = DataNode.Text(rest.Substring(mark + 9, rest.Length - mark - 11));
                    rest = rest.Substring(0, mark);
                }
                Match owner = Regex.Match(rest, @" Owner: ([^.]+)\.$", RegexOptions.CultureInvariant, OutputCases.Timeout);
                string? name = owner.Success ? owner.Groups[1].Value : null;
                foreach (string c in parts.Length > 1 ? parts[1].Split('\n') : Array.Empty<string>())
                {
                    Match m = Regex.Match(c, @"^- (.*?) belongs to (.*)\.$", RegexOptions.CultureInvariant, OutputCases.Timeout);
                    if (m.Success && Tag(m.Groups[1].Value) == tag) name = m.Groups[2].Value;
                }
                DataNode e = DataNode.Object().With("kind", head[0].ToLowerInvariant()).With("tag", tag).With("owner", name == null ? DataNode.Nothing() : DataNode.Text(name)).With("note", note);
                if (head[0] == "Device")
                {
                    string[] d = OutputCases.Groups(rest, @"^(.*?) in room (\d+), bought on (\d+ \w+ \d{4})\.");
                    bool works = rest.Contains("It works.", StringComparison.Ordinal);
                    e.With("name", d[0]).With("room", d[1]).With("bought", Date(d[2], 0)).With("works", DataNode.Bool(works));
                    if (!works && asksRepair)
                    {
                        string[] w = OutputCases.Groups(rest, @"out of order since (\d+ \w+ \d{4}) and is being repaired by ([^.]+)\.");
                        e.With("repair", DataNode.Object().With("by", w[1]).With("since", Date(w[0], 0)));
                    }
                    if (asksReplace && works && String.CompareOrdinal(Date(d[2], 0), "2020") < 0) e.With("replaceBy", Date(d[2], 8));
                }
                else if (head[0] == "Licence")
                {
                    string[] l = OutputCases.Groups(rest, @"^(.*?), (\d+) seats, (no end date|ends on \d+ \w+ \d{4})");
                    string seats = l[1];
                    foreach (string c in parts.Length > 1 ? parts[1].Split('\n') : Array.Empty<string>())
                    {
                        Match m = Regex.Match(c, @"^- (.*?) has (\d+) seats\.$", RegexOptions.CultureInvariant, OutputCases.Timeout);
                        if (m.Success && Tag(m.Groups[1].Value) == tag) seats = m.Groups[2].Value;
                    }
                    e.With("name", l[0]).With("seats", DataNode.Digits(seats)).With("ends", l[2] == "no end date" ? DataNode.Nothing() : DataNode.Text(Date(l[2].Substring(8), 0)));
                }
                else if (head[0] == "Vehicle")
                {
                    string[] v = OutputCases.Groups(rest, @"^plate (.*?), ([\d,]+) km");
                    e.With("plate", v[0]).With("km", DataNode.Digits(v[1].Replace(",", "", StringComparison.Ordinal)));
                }
                else
                {
                    Match things = Regex.Match(rest, @"equipment: ([^.]+)\.", RegexOptions.CultureInvariant, OutputCases.Timeout);
                    e.With("area", DataNode.Digits(OutputCases.Groups(rest, @"^(\d+) square")[0])).With("equipment", DataNode.Texts(things.Success ? things.Groups[1].Value.Split(", ") : Array.Empty<string>()));
                }
                entries.Add(e);
            }
            if (prompt.Contains("ascending order of \"tag\"", StringComparison.Ordinal)) entries.Sort((a, b) => String.CompareOrdinal(a.Get("tag")!.Value, b.Get("tag")!.Value));
            DataNode root = DataNode.Object().With("entries", DataNode.List(entries));
            if (!prompt.Contains("\"summary\" has:", StringComparison.Ordinal)) return root;
            DataNode byKind = DataNode.Object();
            foreach (string kind in new string[] { "room", "vehicle", "licence", "device" }) byKind.With(kind, entries.Count(e => e.Get("kind")!.Value == kind));
            return root.With("summary", DataNode.Object().With("count", entries.Count).With("byKind", byKind)
                .With("outOfOrder", entries.Count(e => e.Get("works")?.Value == "false")).With("withoutOwner", DataNode.Texts(entries.Where(e => e.Get("owner")!.Kind == DataKindEnum.Null).Select(e => e.Get("tag")!.Value))));
        }

        private static DataNode Towns(string prompt)
        {
            List<DataNode> towns = new List<DataNode>();
            List<decimal?> density = new List<decimal?>();
            List<int?> grown = new List<int?>();
            bool dense = prompt.Contains("\"perKm2\": a number", StringComparison.Ordinal);
            foreach (string line in OutputCases.Groups(prompt, @"^Facts:\n([\s\S]*?)\n\n")[0].Split('\n'))
            {
                int? founded = Find(line, @"founded in (\d+)");
                int? area = Find(line, @"covers ([\d,]+) hectares");
                int? now = Find(line, @"had ([\d,]+) residents in 2021");
                int? then = Find(line, @"up from ([\d,]+) in 2011");
                DataNode coast = line.Contains("sits on the coast", StringComparison.Ordinal) ? DataNode.Bool(true) : line.Contains("is far from the sea", StringComparison.Ordinal) ? DataNode.Bool(false) : DataNode.Nothing();
                DataNode t = DataNode.Object().With("town", line.Split(' ')[0]).With("coastal", coast).With("founded", Whole(founded)).With("residents", Whole(now));
                t.With("areaKm2", area == null ? DataNode.Nothing() : DataNode.Digits((area.Value / 100m).ToString("0.##", CultureInfo.InvariantCulture)));
                decimal? per = now == null || area == null ? null : Math.Round(now.Value / (area.Value / 100m), MidpointRounding.AwayFromZero);
                if (dense) t.With("perKm2", per == null ? DataNode.Nothing() : DataNode.Number((long)per.Value));
                t.With("missing", DataNode.Texts(t.Members.Where(m => m.Value.Kind == DataKindEnum.Null).Select(m => m.Key).OrderBy(k => k, StringComparer.Ordinal)));
                towns.Add(t);
                density.Add(per);
                grown.Add(now - then);
            }
            if (prompt.Contains("Describe the town", StringComparison.Ordinal)) return towns[0];
            if (prompt.Contains("By how many residents", StringComparison.Ordinal)) return towns[0].With("answer", grown[0]!.Value);
            if (prompt.Contains("which one had the most?", StringComparison.Ordinal))
            {
                List<DataNode> known = towns.Where(t => t.Get("residents")!.Kind != DataKindEnum.Null).OrderByDescending(t => Int64.Parse(t.Get("residents")!.Value, CultureInfo.InvariantCulture)).ToList();
                return DataNode.Object().With("towns", DataNode.List(towns)).With("known", known.Sum(t => Int64.Parse(t.Get("residents")!.Value, CultureInfo.InvariantCulture))).With("answer", known[0].Get("town")!);
            }
            List<string> ranking = Enumerable.Range(0, towns.Count).Where(i => density[i] != null).OrderByDescending(i => density[i]).Select(i => towns[i].Get("town")!.Value).ToList();
            return DataNode.Object().With("towns", DataNode.List(towns)).With("ranking", DataNode.Texts(ranking)).With("answer", ranking[0]);
        }

        private static DataNode Orders(string prompt)
        {
            List<DataNode> ret = new List<DataNode>();
            List<long> sums = new List<long>();
            bool counted = prompt.Contains("- \"line\":", StringComparison.Ordinal);
            bool last = prompt.Contains("The very last line", StringComparison.Ordinal);
            foreach (string line in prompt.Split("\nOrders:\n")[1].Split('\n'))
            {
                string[] g = OutputCases.Groups(line, @"^- Order (\d+), ([^:]+): (\d+) x (.+?) at (\d+)\.(\d\d) each\.(?: Express, due on (\d+ \w+ \d{4})\.)?( Cancelled\.)?(?: Note: <<(.*)>>)?$");
                if (g[7].Length > 0) continue;
                long quantity = Int64.Parse(g[2], CultureInfo.InvariantCulture);
                long cents = Int64.Parse(g[4] + g[5], CultureInfo.InvariantCulture);
                long sum = quantity * cents;
                DataNode o = DataNode.Object();
                if (counted) o.With("line", sums.Count + 1);
                o.With("order", DataNode.Digits(g[0])).With("customer", g[1]).With("item", g[3]).With("quantity", quantity).With("cents", cents);
                if (prompt.Contains("- \"discount\":", StringComparison.Ordinal) && quantity > 9)
                {
                    decimal tenth = sum * 0.1m;
                    if (tenth != Math.Floor(tenth)) throw new InvalidOperationException("a discount with a fraction of a cent: " + line);
                    o.With("discount", (long)tenth);
                    sum -= (long)tenth;
                }
                if (prompt.Contains("- \"sum\":", StringComparison.Ordinal)) o.With("sum", sum);
                if (prompt.Contains("- \"note\":", StringComparison.Ordinal)) o.With("note", line.EndsWith(">>", StringComparison.Ordinal) ? DataNode.Text(g[8]) : DataNode.Nothing());
                if (g[6].Length > 0) o.With("due", Date(g[6], 0));
                ret.Add(o);
                sums.Add(sum);
                if (counted && sums.Count % 5 == 0) ret.Add(DataNode.Object().With("part", sums.Count / 5).With("sum", sums.TakeLast(5).Sum()));
            }
            if (last) ret.Add(DataNode.Object().With("orders", sums.Count).With("total", sums.Sum()));
            return DataNode.List(ret);
        }

        private static DataNode Settings(string prompt)
        {
            DataNode root = DataNode.ReadJson(prompt.Substring(prompt.IndexOf("\n{\n", StringComparison.Ordinal)));
            if (!prompt.Contains("\nChanges:\n", StringComparison.Ordinal)) return root;
            bool more = prompt.Contains("Add the key \"enabled\"", StringComparison.Ordinal);
            DataNode? services = root.Get("services");
            if (more)
                foreach (DataNode s in services!.Items)
                {
                    s.With("enabled", DataNode.Bool(!s.Members.Any(m => m.Key == "replacedBy")));
                    List<KeyValuePair<string, DataNode>> limits = s.Get("limits")!.Members;
                    for (int i = 0; i < limits.Count; i++)
                        if (limits[i].Key == "memory") limits[i] = new KeyValuePair<string, DataNode>("memory", DataNode.Text(limits[i].Value.Value + "M"));
                        else if (limits[i].Key == "share") limits[i] = new KeyValuePair<string, DataNode>("share", DataNode.Text(limits[i].Value.Value));
                }
            services!.Items.Sort((a, b) => String.CompareOrdinal(a.Get("name")!.Value, b.Get("name")!.Value));
            foreach (DataNode place in services.Items.Append(root))
            {
                int at = place.Members.FindIndex(m => m.Key == "zone");
                place.Members[at] = new KeyValuePair<string, DataNode>("region", place.Members[at].Value);
            }
            Drop(root);
            return root;
        }

        private static void Drop(DataNode n)
        {
            n.Members.RemoveAll(m => m.Value.Kind == DataKindEnum.Null);
            foreach (DataNode child in n.Items.Concat(n.Members.Select(m => m.Value))) Drop(child);
        }

        private static DataNode Nested(string prompt)
        {
            Dictionary<string, string> blocks = Regex.Matches(prompt, @"(?m)^<<<([A-Z]+)\n([\s\S]*?)\n\1>>>$", RegexOptions.CultureInvariant, OutputCases.Timeout).ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);
            DataNode root = DataNode.Object().With("id", DataNode.Digits(OutputCases.Groups(prompt, @"- ""id"": the number (\d+)")[0]));
            foreach (string[] g in OutputCases.All(prompt, @"(?m)^- ""(\w+)"": text, the block ([A-Z]+) letter for letter")) root.With(g[0], blocks[g[1]]);
            if (prompt.Contains("- \"body\":", StringComparison.Ordinal))
            {
                string[] b = OutputCases.Groups(prompt, @"""user"" \(text: ([^)]+)\), ""tries"" \(the number (\d+)\)");
                DataNode body = DataNode.Object().With("user", b[0]).With("tries", DataNode.Digits(b[1])).With("comment", blocks["COMMENT"]);
                if (prompt.Contains("\"filter\"", StringComparison.Ordinal))
                {
                    string[] f = OutputCases.Groups(prompt, @"""path"" \(text: ([^)]+)\), ""say"" \(text, with the quotation marks: ([^)]+)\) and ""max"" \(the number (\d+)\)");
                    body.With("filter", DataNode.Object().With("$json", DataNode.Object().With("path", f[0]).With("say", f[1]).With("max", DataNode.Digits(f[2]))));
                }
                root.With("body", DataNode.Object().With("$json", body));
            }
            if (prompt.Contains("- \"table\":", StringComparison.Ordinal))
            {
                string[] header = OutputCases.Groups(prompt, @"The header is ([\w,]+)\.")[0].Split(',');
                List<DataNode> rows = new List<DataNode> { DataNode.Texts(header) };
                foreach (string remark in blocks["REMARKS"].Split('\n'))
                {
                    DataNode row = DataNode.Texts(new string[] { rows.Count.ToString(CultureInfo.InvariantCulture), remark });
                    if (header.Length > 2) row.Items.Add(DataNode.Object().With("$json", DataNode.Object().With("no", rows.Count).With("remark", remark)));
                    rows.Add(row);
                }
                root.With("table", DataNode.Object().With("$csv", DataNode.List(rows)));
            }
            return root;
        }

        private static DataNode Moved(string prompt)
        {
            List<DataNode> old = DataNode.ReadJson(prompt.Split("\nVersion 1:\n")[1]).Items;
            List<DataNode> ret = new List<DataNode>();
            foreach (DataNode o in old)
            {
                Dictionary<string, DataNode> left = o.Members.ToDictionary(m => m.Key, m => m.Value, StringComparer.Ordinal);
                if (left.TryGetValue("deleted", out DataNode? gone) && gone.Value == "true") continue;
                left.Remove("deleted");
                DataNode n = DataNode.Object();
                string name = Take(left, "name")!.Value;
                bool firm = Take(left, "type")?.Value == "company";
                if (firm) n.With("company", name);
                else
                {
                    string[] words = OutputCases.Groups(name, @"^(\S+) (\S+)$");
                    n.With("last", words[1]).With("first", words[0]);
                }
                n.With("id", Take(left, "id")!).With("enabled", DataNode.Bool(Take(left, "active")!.Value == "yes"));
                n.With("phone", left.ContainsKey("phone") ? Take(left, "phone")! : DataNode.Text("none"));
                if (left.ContainsKey("tags"))
                {
                    string tags = Take(left, "tags")!.Value;
                    n.With("tags", DataNode.Texts(tags == "" ? Array.Empty<string>() : tags.Split(';')));
                    n.With("creditCents", (long)(Decimal.Parse(Take(left, "credit")!.Value, CultureInfo.InvariantCulture) * 100));
                }
                if (left.ContainsKey("joined"))
                {
                    string[] d = Take(left, "joined")!.Value.Split('.');
                    n.With("joined", d[2] + "-" + d[1] + "-" + d[0]);
                    n.With("address", DataNode.Object().With("postcode", Int32.Parse(Take(left, "zip")!.Value, CultureInfo.InvariantCulture).ToString("00000", CultureInfo.InvariantCulture)).With("city", Take(left, "city")!).With("street", Take(left, "street")!));
                }
                DataNode? vat = Take(left, "vat");
                if (firm) n.With("vat", vat!);
                if (left.ContainsKey("referredBy"))
                {
                    DataNode to = Take(left, "referredBy")!;
                    DataNode? target = old.SingleOrDefault(x => x.Get("id")!.Value == to.Value);
                    n.With("referredBy", target == null || target.Get("deleted") is { Value: "true" } ? DataNode.Nothing() : target.Get("name")!);
                    DataNode? level = Take(left, "level");
                    n.With("grade", level == null || level.Value == "0" ? DataNode.Text("basic") : level.Value == "1" ? DataNode.Text("silver") : level.Value == "2" ? DataNode.Text("gold") : level);
                }
                if (left.Count > 0)
                {
                    DataNode extra = DataNode.Object();
                    foreach (KeyValuePair<string, DataNode> x in left) extra.With(x.Key, x.Value);
                    n.With("extra", extra);
                }
                ret.Add(n);
            }
            return DataNode.List(ret);
        }

        private static DataNode? Take(Dictionary<string, DataNode> from, string key)
        {
            from.Remove(key, out DataNode? ret);
            return ret;
        }

        private static string Tag(string loose)
        {
            return loose.Substring(0, 2).ToUpperInvariant() + "-" + loose.Substring(3).PadLeft(4, '0');
        }

        private static string Date(string written, int years)
        {
            string[] months = new string[] { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
            string[] p = written.Split(' ');
            return (Int32.Parse(p[2], CultureInfo.InvariantCulture) + years).ToString(CultureInfo.InvariantCulture) + "-" + (Array.IndexOf(months, p[1]) + 1).ToString("00", CultureInfo.InvariantCulture) + "-" + p[0].PadLeft(2, '0');
        }

        private static int? Find(string line, string pattern)
        {
            Match m = Regex.Match(line, pattern, RegexOptions.CultureInvariant, OutputCases.Timeout);
            return m.Success ? Int32.Parse(m.Groups[1].Value, NumberStyles.AllowThousands, CultureInfo.InvariantCulture) : null;
        }

        private static DataNode Whole(int? value)
        {
            return value == null ? DataNode.Nothing() : DataNode.Number(value.Value);
        }
    }
}

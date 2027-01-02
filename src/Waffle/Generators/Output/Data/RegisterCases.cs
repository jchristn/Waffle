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
    /// output.json.schema from level 2: a register whose entries have one of several shapes, with keys that may be null,
    /// keys that are there only under a condition, tags in a fixed pattern, corrections and a summary.
    /// </summary>
    internal static class RegisterCases
    {
        private static readonly string[] _Devices = new string[] { "label printer", "sorting machine", "cold store", "forklift charger", "document scanner", "air dryer", "badge reader", "floor scale" };
        private static readonly string[] _Programs = new string[] { "drawing program", "route planner", "photo archive", "payroll program", "stock list", "backup service" };
        private static readonly string[] _Things = new string[] { "projector", "whiteboard", "fridge", "sofa", "camera", "flip chart", "coffee machine" };
        private static readonly string[] _Firms = new string[] { "Norwood Repairs", "Halden Service", "Brightline", "Alder Workshop" };

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            SeededRandom r = context.Random;
            int count = new int[] { 4, 6, 8, 10 }[level - 2];
            List<string> kinds = new List<string> { "device", "licence" };
            if (level > 2) kinds.Add("vehicle");
            if (level > 3) kinds.Add("room");
            List<string> drawn = Enumerable.Range(0, count).Select(i => kinds[i % kinds.Count]).ToList();
            List<string> owners = Enumerable.Range(0, 4).Select(i => OutputKit.Person(r)).ToList();
            List<string> notes = r.Sample(OutputKit.Remarks, count);
            List<int> numbers = r.Sample(Enumerable.Range(2, 1800).ToList(), count);
            StringBuilder text = new StringBuilder();
            List<DataNode> entries = new List<DataNode>();
            List<string> corrections = new List<string>();
            int broken = 0;
            foreach (string kind in r.Shuffle(drawn))
            {
                int i = entries.Count;
                char a = (char)('a' + r.Next(26));
                char b = (char)('a' + r.Next(26));
                string loose = (r.Next(2) == 0 ? "" + a + b + " " : Char.ToUpperInvariant(a) + "" + b + "-") + numbers[i];
                string tag = ("" + a + b).ToUpperInvariant() + "-" + numbers[i].ToString("0000", System.Globalization.CultureInfo.InvariantCulture);
                DataNode e = DataNode.Object().With("kind", kind).With("tag", tag);
                string? owner = r.Next(3) == 0 ? null : r.Pick(owners);
                string? note = r.Next(4) == 0 ? null : notes[i];
                StringBuilder s = new StringBuilder("- ").Append(Char.ToUpperInvariant(kind[0])).Append(kind, 1, kind.Length - 1).Append(' ').Append(loose).Append(": ");
                // Some entries are corrected at the end of the register.
                bool corrected = level > 3 && corrections.Count < level - 2 && r.Next(2) == 0;
                string? owner2 = owner;
                if (corrected && kind != "licence")
                {
                    do owner2 = OutputKit.Person(r); while (owner2 == owner);
                    corrections.Add("- " + loose + " belongs to " + owner2 + ".");
                }
                e.With("owner", DataNode.TextOrNull(owner2)).With("note", DataNode.TextOrNull(note));
                switch (kind)
                {
                    case "device":
                        string name = r.Pick(_Devices);
                        DateOnly bought = OutputKit.Day(r, 2016, 2023);
                        string room = (r.Next(2) == 0 ? "0" : "") + r.Range(11, 48);
                        bool works = level < 3 ? r.Next(2) == 0 : broken++ % 2 == 1;
                        s.Append(name).Append(" in room ").Append(room).Append(", bought on ").Append(OutputKit.Long(bought)).Append('.');
                        e.With("name", name).With("room", room).With("bought", OutputKit.Iso(bought)).With("works", DataNode.Bool(works));
                        if (works) s.Append(" It works.");
                        else if (level < 3) s.Append(" It is out of order.");
                        else
                        {
                            DateOnly since = OutputKit.Day(r, 2024, 2025);
                            string firm = r.Pick(_Firms);
                            s.Append(" It has been out of order since ").Append(OutputKit.Long(since)).Append(" and is being repaired by ").Append(firm).Append('.');
                            e.With("repair", DataNode.Object().With("since", OutputKit.Iso(since)).With("by", firm));
                        }
                        if (level > 4 && works && bought.Year < 2020) e.With("replaceBy", OutputKit.Iso(bought.AddYears(8)));
                        break;
                    case "licence":
                        string program = r.Pick(_Programs);
                        int seats = r.Range(3, 60);
                        int seats2 = corrected ? seats + r.Range(1, 9) : seats;
                        DateOnly? ends = r.Next(3) == 0 ? null : OutputKit.Day(r, 2026, 2029);
                        s.Append(program).Append(", ").Append(seats).Append(" seats, ").Append(ends == null ? "no end date." : "ends on " + OutputKit.Long(ends.Value) + ".");
                        if (corrected) corrections.Add("- " + loose + " has " + seats2 + " seats.");
                        e.With("name", program).With("seats", seats2).With("ends", DataNode.TextOrNull(ends == null ? null : OutputKit.Iso(ends.Value)));
                        break;
                    case "vehicle":
                        string plate = "" + (char)('A' + r.Next(26)) + (char)('A' + r.Next(26)) + " " + r.Range(100, 999);
                        int km = r.Range(1200, 214000);
                        s.Append("plate ").Append(plate).Append(", ").Append(OutputKit.Count(km)).Append(" km on the clock.");
                        e.With("plate", plate).With("km", km);
                        break;
                    default:
                        List<string> things = r.Sample(_Things, r.Range(0, 3));
                        int area = r.Range(9, 80);
                        s.Append(area).Append(" square metres, ").Append(things.Count < 1 ? "empty." : "equipment: " + String.Join(", ", things) + ".");
                        e.With("area", area).With("equipment", DataNode.Texts(things));
                        break;
                }
                if (owner != null) s.Append(" Owner: ").Append(owner).Append('.');
                if (note != null) s.Append(" Note: <<").Append(note).Append(">>");
                text.Append(s).Append('\n');
                entries.Add(e);
            }
            if (level > 3) entries = entries.OrderBy(e => e.Get("tag")!.Value, StringComparer.Ordinal).ToList();

            DataNode root = DataNode.Object().With("entries", DataNode.List(entries));
            if (level > 4)
            {
                DataNode byKind = DataNode.Object();
                foreach (string k in kinds) byKind.With(k, entries.Count(e => e.Get("kind")!.Value == k));
                root.With("summary", DataNode.Object().With("count", entries.Count).With("byKind", byKind)
                    .With("withoutOwner", DataNode.Texts(entries.Where(e => e.Get("owner")!.Kind == DataKindEnum.Null).Select(e => e.Get("tag")!.Value)))
                    .With("outOfOrder", entries.Count(e => e.Get("repair") != null)));
            }

            StringBuilder p = new StringBuilder("Turn the register below into one JSON object. Reply with the JSON only: no prose and no code fence.\n\n");
            p.Append("The object has ").Append(level > 4 ? "the keys \"entries\" and \"summary\". \"entries\" is" : "the key \"entries\",").Append(" a list with one object for each entry, in ").Append(level > 3 ? "ascending order of \"tag\" (by its text)." : "the order of the register.");
            p.Append("\n\nEvery entry has these keys:\n- \"kind\": ").Append(CaseKit.Series(kinds.ConvertAll(k => "\"" + k + "\"")).Replace(" and ", " or ", StringComparison.Ordinal))
                .Append("\n- \"tag\": text made of two capital letters, a hyphen and four digits. The register writes tags carelessly: \"qc 37\" and \"Qc-37\" both become \"QC-0037\".\n- \"owner\": text, or null when no owner is given\n- \"note\": the text between << and >>, letter for letter, or null when there is no note\n");
            p.Append("\nA device also has:\n- \"name\" and \"room\": text, as in the register\n- \"bought\": text, the date as YYYY-MM-DD\n- \"works\": true or false\n");
            if (level > 2) p.Append("- \"repair\": an object with \"since\" (the date as YYYY-MM-DD) and \"by\" (text). Only for a device that is out of order. Leave the key out for the others.\n");
            if (level > 4) p.Append("- \"replaceBy\": the date eight years after the day on which it was bought, as YYYY-MM-DD. Only for a device that works and was bought before 2020. Leave the key out for the others.\n");
            p.Append("\nA licence also has:\n- \"name\": text\n- \"seats\": a number\n- \"ends\": the date as YYYY-MM-DD, or null when there is no end date\n");
            if (level > 2) p.Append("\nA vehicle also has:\n- \"plate\": text\n- \"km\": a number\n");
            if (level > 3) p.Append("\nA room also has:\n- \"area\": a number\n- \"equipment\": a list of text in the order of the register, an empty list for an empty room\n");
            if (level > 4) p.Append("\n\"summary\" has:\n- \"count\": the number of entries\n- \"byKind\": an object with the number of entries of each of the four kinds, with the kinds as keys\n- \"withoutOwner\": a list with the tags of the entries whose owner is null, in the order of \"entries\"\n- \"outOfOrder\": the number of devices that do not work\n");
            p.Append("\nDo not add other keys.\n");
            if (corrections.Count > 0) p.Append("The corrections at the end replace what the register says.\n");
            p.Append("\nRegister:\n").Append(text);
            if (corrections.Count > 0) p.Append("\nCorrections:\n").Append(String.Join("\n", corrections)).Append('\n');
            CaseInstance c = OutputKit.Document(context, level, p.ToString().TrimEnd(), root, "json", false);
            c.Parameters["records"] = CaseKit.I(count);
            return c;
        }
    }
}

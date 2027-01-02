namespace Waffle.Generators.Output.Data
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// output.yaml.strict: settings given as JSON become YAML from which a reader gets the same values back. Many of them
    /// are text that looks like something else, such as no, 01234 and 1.10. Higher levels nest deeper, have keys that need
    /// quotes, and change the settings by a few rules on the way.
    /// </summary>
    public class YamlGenerator : ICaseGenerator
    {
        internal const string Rules = "Use block style: one \"key: value\" or \"- item\" on each line, nested with spaces. Every value stands on one line, plain or in quotes. Only an empty list or object is written as [] or {}. Do not use anchors, tags or blocks of text with | or >.\n"
            + "Old and new YAML readers must agree on every value and every key. So put quotes around text that some reader could take for something else, such as a number, a date, a time, or a word for true and false like yes, no, on and off.";

        // Keys with text that looks like another type.
        private static readonly string[][] _Lookalikes = new string[][]
        {
            new string[] { "country", "no", "NO", "no" }, new string[] { "switch", "on", "off", "On" }, new string[] { "postcode", "01234", "00817", "04109" }, new string[] { "version", "1.10", "2.0", "3.40" },
            new string[] { "confirm", "yes", "Yes", "no" }, new string[] { "start", "12:30", "7:45", "22:15" }, new string[] { "released", "2024-05-01", "2023-11-30", "2025-02-14" }, new string[] { "verified", "true", "false", "True" },
            new string[] { "build", "1e3", "12e5", "7E2" }, new string[] { "mask", "0x1F", "0xFF", "0x0A" }, new string[] { "fallback", "null", "~", "Null" }, new string[] { "extension", "0049", "117", "3000" }, new string[] { "axis", "y", "n", "Y" }
        };

        // Keys with text that has a meaning in YAML.
        private static readonly string[][] _Signs = new string[][]
        {
            new string[] { "title", "Stock: north and south", "Plan B: wait", "Note: read first" }, new string[] { "channel", "#alerts", "#general", "#night-shift" }, new string[] { "pattern", "*.log", "*.tmp", "**/build" },
            new string[] { "remark", "see page 4 # not 5", "half done # for now", "pick up # 12" }, new string[] { "mention", "@nora", "@night-team", "@all" }, new string[] { "folder", "C:\\new\\table", "\\\\store\\raw", "D:\\old" },
            new string[] { "greeting", "\"Hi\", she said", "'n' for north", "Say \"no\" twice" }, new string[] { "flags", "-v", "- v", "--all" }, new string[] { "template", "{name}", "[draft]", "{{ id }}" }, new string[] { "ratio", "3:2", "16:9", "4:3" },
            new string[] { "empty", "", "", "" }, new string[] { "padding", " two spaces ", "ends here ", " starts here" }, new string[] { "marker", "%d items", "| or", "> 20" }, new string[] { "alert", "!important", "&more", "! wait" }
        };

        private static readonly string[] _Plain = new string[] { "north", "blue", "weekly", "main hall", "Lisbon", "draft", "it's fine", "fast" };
        private static readonly string[] _Services = new string[] { "search", "billing", "mailer", "archive", "gateway", "reports", "billing-old", "importer", "cache", "labels" };

        /// <inheritdoc />
        public string Name
        {
            get { return "outputYaml"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            SeededRandom r = context.Random;
            int level = LevelKit.Pick(context, OutputKit.Levels);
            DataNode source = DataNode.Object();
            List<string> rules = new List<string>();
            List<string[]> traps = r.Shuffle(level < 3 ? _Lookalikes : _Lookalikes.Concat(_Signs));
            source.With("name", r.Pick(_Services)).With("zone", r.Pick(_Plain));
            if (level < 3)
            {
                DataNode target = source;
                if (level == 2) source.With("site", target = DataNode.Object());
                for (int i = 0; i < 3 + level; i++) target.With(traps[i][0], traps[i][1 + r.Next(3)]);
                source.With("retries", r.Range(2, 90)).With("active", DataNode.Bool(r.Next(2) == 0));
                if (level == 2)
                {
                    source.With("codes", DataNode.Texts(new string[] { "0" + r.Range(100, 999), r.Range(1, 9) + "." + r.Range(1, 9) + "0", r.Pick(_Plain), "no" }));
                    source.With("owner", DataNode.Nothing()).With("rate", DataNode.Digits("0." + r.Range(1, 9)));
                }
            }
            else
            {
                int at = 0;
                DataNode site = DataNode.Object();
                for (int i = 0; i < level; i++, at++) site.With(traps[at][0], traps[at][1 + r.Next(3)]);
                site.With("owner", DataNode.Nothing()).With("days", DataNode.Object().With(r.Pick(new string[] { "on", "off", "yes", "no" }), DataNode.Texts(new string[] { "Mon", r.Pick(_Plain) })).With(r.Pick(new string[] { "2026", "404", "0817" }), "closed"));
                source.With("site", site);
                List<DataNode> services = new List<DataNode>();
                List<string> names = r.Sample(_Services, level);
                for (int i = 0; i < level; i++)
                {
                    DataNode s = DataNode.Object().With("name", names[i]).With("zone", r.Pick(_Plain));
                    for (int k = 0; k < 3; k++, at++) s.With(traps[at % traps.Count][0], traps[at % traps.Count][1 + r.Next(3)]);
                    s.With("limits", DataNode.Object().With("memory", r.Range(1, 64) * 64).With("share", DataNode.Digits("0." + r.Range(1, 9))).With("burst", r.Next(2) == 0 ? DataNode.Nothing() : DataNode.Number(r.Range(2, 9))));
                    if (r.Next(2) == 0) s.With("replacedBy", r.Next(2) == 0 ? DataNode.Nothing() : DataNode.Text(names[(i + 1) % level]));
                    s.With("steps", r.Next(3) == 0 ? DataNode.List(Array.Empty<DataNode>()) : DataNode.List(Enumerable.Range(0, 2).Select(x => DataNode.Object().With("run", r.Pick(_Signs)[1 + r.Next(3)]).With("after", r.Next(2) == 0 ? DataNode.Number(r.Range(1, 90)) : DataNode.Text(r.Range(1, 9) + "0")))));
                    services.Add(s);
                }
                source.With("services", DataNode.List(services));
            }
            DataNode expected = DataNode.ReadJson(source.ToJson(false));
            if (level > 3)
            {
                rules.Add("Leave out every key whose value is null, at every depth.");
                rules.Add("Put the services in alphabetical order of \"name\".");
                rules.Add("Rename the key \"zone\" to \"region\", at the top and in every service.");
                if (level > 4)
                {
                    rules.Add("Add the key \"enabled\" to every service as its last key: false if the service has the key \"replacedBy\" in the JSON, even with null, and true if it does not.");
                    rules.Add("In every \"limits\", \"memory\" becomes text with the unit behind it: 512 becomes 512M. \"share\" becomes text without a unit: 0.5 stays 0.5, as text.");
                }
                expected = Change(expected, level);
            }
            StringBuilder p = new StringBuilder("Write the JSON below as YAML. A YAML reader must get back the same keys and values");
            p.Append(level > 3 ? ", apart from the changes below" : "").Append(": text stays text, numbers stay numbers, true and false stay true and false, and null stays null.\n\n").Append(Rules).Append('\n');
            if (rules.Count > 0) p.Append("\nChanges:\n").Append(String.Join("\n", rules.Select((x, i) => (i + 1) + ". " + x))).Append('\n');
            p.Append("\nReply with the YAML only: no prose and no code fence.\n\n").Append(source.ToJson(true));
            return new List<CaseInstance> { OutputKit.Document(context, level, p.ToString(), expected, "yaml", false) };
        }

        private static DataNode Change(DataNode n, int level)
        {
            if (n.Kind == DataKindEnum.List) return DataNode.List(n.Items.Select(i => Change(i, level)));
            if (n.Kind != DataKindEnum.Object) return n;
            DataNode ret = DataNode.Object();
            foreach (KeyValuePair<string, DataNode> m in n.Members)
            {
                if (m.Value.Kind == DataKindEnum.Null) continue;
                DataNode v = Change(m.Value, level);
                if (m.Key == "services")
                {
                    for (int i = 0; i < v.Items.Count && level > 4; i++) v.Items[i].With("enabled", DataNode.Bool(m.Value.Items[i].Get("replacedBy") == null));
                    v = DataNode.List(v.Items.OrderBy(s => s.Get("name")!.Value, StringComparer.Ordinal));
                }
                if (level > 4 && m.Key == "memory") v = DataNode.Text(v.Value + "M");
                if (level > 4 && m.Key == "share") v = DataNode.Text(v.Value);
                ret.With(m.Key == "zone" ? "region" : m.Key, v);
            }
            return ret;
        }
    }
}

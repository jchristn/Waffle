namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Corrects the manifest of an agency.retry case with nothing but the documents in its files, without the code of the
    /// generator and without the check command. Thread safe (stateless).
    /// </summary>
    public static class RetrySolver
    {
        /// <summary>
        /// The subjects, each with a document of the same name.
        /// </summary>
        public static readonly IReadOnlyList<string> Subjects = new List<string> { "calendar", "versions", "ports", "teams", "memory", "copies", "steps" };

        /// <summary>
        /// Apply the document of one subject to the whole manifest.
        /// </summary>
        /// <param name="subject">Subject.</param>
        /// <param name="files">Files. Not null.</param>
        /// <param name="manifest">Manifest, which is changed. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="ArgumentException">Unknown subject.</exception>
        public static void Apply(string subject, Dictionary<string, string> files, JsonObject manifest)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(files);
            ArgumentNullException.ThrowIfNull(manifest);
            string text = files["docs/" + subject + ".md"];
            SortedDictionary<string, JsonObject> services = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, JsonNode?> s in (JsonObject)manifest["services"]!) services[s.Key] = (JsonObject)s.Value!;
            switch (subject)
            {
                case "calendar": Calendar(text, manifest); break;
                case "versions": Versions(text, services); break;
                case "ports": Ports(text, services); break;
                case "teams": Teams(text, services); break;
                case "memory": Memory(text, services); break;
                case "copies": Copies(text, services); break;
                case "steps": Steps(services); break;
                default: throw new ArgumentException("Unknown subject '" + subject + "'.", nameof(subject));
            }
        }

        /// <summary>
        /// Paths and values of everything in a manifest that differs from another one, as "path: value".
        /// </summary>
        /// <param name="from">One manifest. Not null.</param>
        /// <param name="to">The other one, whose values are returned. Not null.</param>
        /// <returns>Differences by path.</returns>
        public static Dictionary<string, string> Differences(JsonObject from, JsonObject to)
        {
            ArgumentNullException.ThrowIfNull(from);
            ArgumentNullException.ThrowIfNull(to);
            Dictionary<string, string> a = Leaves(from, "");
            Dictionary<string, string> b = Leaves(to, "");
            if (!a.Keys.SequenceEqual(b.Keys)) throw new InvalidOperationException("The manifests have different fields.");
            return b.Where(x => a[x.Key] != x.Value).ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
        }

        private static Dictionary<string, string> Leaves(JsonNode? node, string path)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            if (node is JsonObject o) foreach (KeyValuePair<string, JsonNode?> p in o) foreach (KeyValuePair<string, string> l in Leaves(p.Value, path + "/" + p.Key)) ret[l.Key] = l.Value;
            else ret[path] = node is JsonArray ? node.ToJsonString() : node!.ToString();
            return ret;
        }

        private static void Calendar(string text, JsonObject manifest)
        {
            HashSet<string> closed = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(text, "- ([0-9-]{10}) \\((\\w+)\\)"))
            {
                closed.Add(m.Groups[1].Value);
                if (DateOnly.ParseExact(m.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture).DayOfWeek.ToString() != m.Groups[2].Value) throw new InvalidOperationException("Wrong day of the week: " + m.Value);
            }
            int step = One(text, "next day after", "last day before") ? 1 : -1;
            DateOnly day = DateOnly.ParseExact(manifest["date"]!.GetValue<string>(), "yyyy-MM-dd", CultureInfo.InvariantCulture);
            while (day.DayOfWeek < DayOfWeek.Monday || day.DayOfWeek > DayOfWeek.Thursday || closed.Contains(day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture))) day = day.AddDays(step);
            manifest["date"] = day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private static void Versions(string text, SortedDictionary<string, JsonObject> services)
        {
            bool same = One(text, "with the same first number", "that is lower than it");
            List<List<string>> rows = Rows(text);
            foreach (KeyValuePair<string, JsonObject> s in services)
            {
                string current = s.Value["version"]!.GetValue<string>();
                List<List<string>> own = rows.Where(r => r[0] == s.Key).ToList();
                if (own.Single(r => r[1] == current)[2] == "released") continue;
                Version old = Version.Parse(current);
                s.Value["version"] = own.Where(r => r[2] == "released").Select(r => Version.Parse(r[1])).Where(v => same ? v.Major == old.Major : v < old).Max()!.ToString();
            }
        }

        private static void Ports(string text, SortedDictionary<string, JsonObject> services)
        {
            Match range = Regex.Match(text, "from ([0-9]+) to ([0-9]+)\\. The ports ([0-9]+) and ([0-9]+)");
            bool firstKeeps = One(text, "name comes first", "name comes last");
            bool lowest = One(text, "gets the lowest", "gets the highest");
            foreach (IGrouping<int, KeyValuePair<string, JsonObject>> g in services.GroupBy(s => s.Value["port"]!.GetValue<int>()).Where(g => g.Count() > 1).ToList())
            {
                if (g.Count() != 2) throw new InvalidOperationException("More than two services have port " + g.Key + ".");
                JsonObject moves = (firstKeeps ? g.Last() : g.First()).Value;
                HashSet<int> taken = new HashSet<int>(services.Values.Select(s => s["port"]!.GetValue<int>())) { Number(range, 3), Number(range, 4) };
                IEnumerable<int> free = Enumerable.Range(Number(range, 1), Number(range, 2) - Number(range, 1) + 1).Where(p => !taken.Contains(p));
                moves["port"] = lowest ? free.Min() : free.Max();
            }
        }

        private static void Teams(string text, SortedDictionary<string, JsonObject> services)
        {
            List<string> current = Regex.Match(text, "look after services: ([^.]+)\\.").Groups[1].Value.Split(", ").ToList();
            Dictionary<string, string> successors = Rows(text).ToDictionary(r => r[0], r => r[1], StringComparer.Ordinal);
            foreach (JsonObject s in services.Values)
            {
                string team = s["team"]!.GetValue<string>();
                while (!current.Contains(team)) team = successors[team];
                s["team"] = team;
            }
        }

        private static void Memory(string text, SortedDictionary<string, JsonObject> services)
        {
            bool larger = One(text, "next larger size", "next smaller size");
            Dictionary<string, List<int>> sizes = Rows(text).ToDictionary(r => r[0], r => r[1].Split(", ").Select(n => Int32.Parse(n, CultureInfo.InvariantCulture)).ToList(), StringComparer.Ordinal);
            foreach (JsonObject s in services.Values)
            {
                int asked = s["memory_mb"]!.GetValue<int>();
                List<int> own = sizes[s["nodes"]!.GetValue<string>()];
                if (!own.Contains(asked)) s["memory_mb"] = larger ? own.Where(n => n > asked).Min() : own.Where(n => n < asked).Max();
            }
        }

        private static void Copies(string text, SortedDictionary<string, JsonObject> services)
        {
            int step = One(text, "next higher number", "next lower number") ? 1 : -1;
            Dictionary<string, int> zones = Rows(text).ToDictionary(r => r[0], r => Int32.Parse(r[1], CultureInfo.InvariantCulture), StringComparer.Ordinal);
            foreach (JsonObject s in services.Values)
            {
                int copies = s["copies"]!.GetValue<int>();
                while (copies % zones[s["nodes"]!.GetValue<string>()] != 0) copies += step;
                if (copies < 1) throw new InvalidOperationException("No copies are left.");
                s["copies"] = copies;
            }
        }

        private static void Steps(SortedDictionary<string, JsonObject> services)
        {
            List<string> early = services.Where(s => Last(s.Value, services) >= s.Value["step"]!.GetValue<int>()).Select(s => s.Key).ToList();
            if (early.Count > 1) throw new InvalidOperationException("More than one service starts too early.");
            foreach (string name in early)
            {
                if (services.Values.Any(s => ((JsonArray)s["needs"]!).Any(n => n!.GetValue<string>() == name))) throw new InvalidOperationException("Another service needs " + name + ".");
                services[name]["step"] = Last(services[name], services) + 1;
            }
        }

        private static int Last(JsonObject service, SortedDictionary<string, JsonObject> services)
        {
            return ((JsonArray)service["needs"]!).Select(n => services[n!.GetValue<string>()]["step"]!.GetValue<int>()).DefaultIfEmpty(0).Max();
        }

        // True for the first text, false for the second. Exactly one of them must be there.
        private static bool One(string text, string first, string second)
        {
            bool ret = text.Contains(first, StringComparison.Ordinal);
            if (ret == text.Contains(second, StringComparison.Ordinal)) throw new InvalidOperationException("Expected either <" + first + "> or <" + second + "> in: " + text);
            return ret;
        }

        private static List<List<string>> Rows(string text)
        {
            return text.Split('\n').Where(l => l.StartsWith("| ", StringComparison.Ordinal)).Skip(1).Select(l => l.Trim('|').Split('|').Select(x => x.Trim()).ToList()).ToList();
        }

        private static int Number(Match match, int group)
        {
            return Int32.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
        }
    }
}

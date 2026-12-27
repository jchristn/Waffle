namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Tools;
    using Waffle.Hashing;

    /// <summary>
    /// Builds the release of one agency.retry case: a manifest that follows seven documented rules, and for each rule one
    /// value that can be wrong. The rules look at different fields, so the order of the corrections does not matter.
    /// </summary>
    internal sealed class RetryRelease
    {
        private const int _CalendarDays = 40;
        private const int _PortCount = 24;
        private const int _MaxCopies = 60;

        private static readonly IReadOnlyList<string> _Groups = new List<string> { "granite", "basalt", "marble", "slate", "quartz", "chalk" };
        private static readonly IReadOnlyList<int> _Sizes = new List<int> { 256, 384, 512, 640, 768, 896, 1024, 1280, 1536, 1792, 2048, 2560, 3072 };

        private readonly SeededRandom _Random;
        private readonly string _ManifestName;
        private readonly List<string> _Names = new List<string>();
        private readonly JsonObject _Services = new JsonObject();

        // The manifest with every value right.
        internal JsonObject Manifest { get; } = new JsonObject();

        internal List<RetryTopic> Topics { get; } = new List<RetryTopic>();

        internal RetryRelease(SeededRandom random, string manifestName, string id)
        {
            ArgumentNullException.ThrowIfNull(random);
            _Random = random;
            _ManifestName = Guard.NotBlank(manifestName, nameof(manifestName));
            Manifest["release"] = Guard.NotBlank(id, nameof(id));
            Manifest["date"] = "";
            Manifest["services"] = _Services;
            int count = random.Range(5, 7);
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            while (_Names.Count < count)
            {
                string name = random.Pick(AgencyKit.ServicePrefixes) + "-" + random.Pick(AgencyKit.ServiceSuffixes);
                if (used.Add(name)) _Names.Add(name);
            }
            foreach (string name in _Names)
                _Services[name] = new JsonObject { ["version"] = "", ["port"] = 0, ["team"] = "", ["nodes"] = "", ["memory_mb"] = 0, ["copies"] = 0, ["step"] = 0, ["needs"] = new JsonArray() };
            Calendar();
            Versions();
            Ports();
            Teams();
            List<string> groups = random.Sample(_Groups, 3);
            for (int i = 0; i < _Names.Count; i++) Service(_Names[i])["nodes"] = groups[i < groups.Count ? i : random.Next(groups.Count)];
            Memory(groups);
            Copies(groups);
            Steps();
        }

        internal static string Render(JsonObject manifest)
        {
            ArgumentNullException.ThrowIfNull(manifest);
            using (MemoryStream ms = new MemoryStream())
            {
                using (Utf8JsonWriter w = new Utf8JsonWriter(ms, new JsonWriterOptions { Indented = true })) manifest.WriteTo(w);
                // The writer uses the line ending of the operating system.
                return Encoding.UTF8.GetString(ms.ToArray()).Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
            }
        }

        private JsonObject Service(string name)
        {
            return (JsonObject)_Services[name]!;
        }

        private RetryTopic Topic(string name, string document, string? service, string field, string wrong, string right)
        {
            RetryTopic ret = new RetryTopic(name, document, service, field, wrong, right);
            Topics.Add(ret);
            return ret;
        }

        private ToolRule Rule(ToolRuleEnum kind, string field, string message, IEnumerable<string>? values)
        {
            return new ToolRule { Kind = kind, Path = _ManifestName, Field = field, Message = message, Values = values == null ? new List<string>() : values.ToList() };
        }

        private static string Text(string value)
        {
            return "\"" + value + "\"";
        }

        // The date falls on a closed day, and so may the day next to it.
        private void Calendar()
        {
            bool later = _Random.Next(2) == 0;
            int direction = later ? 1 : -1;
            DateTime wrong = ToolsKit.Date(_Random, 2, 11);
            while (IsWeekend(wrong)) wrong = wrong.AddDays(1);
            SortedSet<DateTime> closed = new SortedSet<DateTime> { wrong };
            if (_Random.Next(2) == 0) closed.Add(wrong.AddDays(direction));
            while (closed.Count(d => !IsWeekend(d)) < 5) closed.Add(wrong.AddDays(_Random.Range(-25, 25)));
            closed.RemoveWhere(IsWeekend);
            DateTime right = wrong;
            while (IsWeekend(right) || closed.Contains(right)) right = right.AddDays(direction);
            StringBuilder sb = new StringBuilder("# Release days\n\nReleases go out from Monday to Thursday. The company is also closed on these days:\n\n");
            foreach (DateTime d in closed) sb.Append("- ").Append(ToolsKit.Iso(d)).Append(" (").Append(d.DayOfWeek.ToString()).Append(")\n");
            sb.Append("\nA release that is planned for a day without releases moves to the ").Append(later ? "next day after" : "last day before").Append(" it on which releases go out.\n");
            RetryTopic topic = Topic("calendar", sb.ToString(), null, "date", Text(ToolsKit.Iso(wrong)), Text(ToolsKit.Iso(right)));
            Manifest["date"] = ToolsKit.Iso(right);
            topic.Rules.Add(Rule(ToolRuleEnum.FieldNotIn, "date", "nobody is on duty on {value}",
                Enumerable.Range(-_CalendarDays, 2 * _CalendarDays + 1).Select(n => wrong.AddDays(n)).Where(d => IsWeekend(d) || closed.Contains(d)).Select(d => Text(ToolsKit.Iso(d)))));
        }

        // Friday counts as well.
        private static bool IsWeekend(DateTime day)
        {
            return day.DayOfWeek == DayOfWeek.Friday || day.DayOfWeek == DayOfWeek.Saturday || day.DayOfWeek == DayOfWeek.Sunday;
        }

        // Second numbers pass from one digit to two, where a comparison as text goes wrong.
        private void Versions()
        {
            bool same = _Random.Next(2) == 0;
            string moved = _Random.Pick(_Names);
            string wrong = "";
            string right = "";
            StringBuilder sb = new StringBuilder("# Versions\n\nOnly versions with the state released may be in a release. A released version stays as it is, even if there is a newer one.\n\n"
                + "A version with another state is replaced by the highest released version of the same service "
                + (same ? "with the same first number" : "that is lower than it") + ". Version numbers are compared part by part, as numbers: 1.10.0 is higher than 1.9.0.\n\n| Service | Version | State |\n|---|---|---|\n");
            Dictionary<string, List<string>> released = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (string name in _Names)
            {
                int major = _Random.Range(2, 6);
                List<string> versions = new List<string> { Version(major - 1, _Random.Range(11, 15)) };
                int minor = _Random.Range(5, 7);
                for (int i = 0; i < 5; i++)
                {
                    versions.Add(Version(major, minor));
                    minor += _Random.Range(1, 2);
                }
                versions.Add(Version(major + 1, 0));
                // The third version of the current line is the one that cannot be had.
                List<string> states = new List<string> { "released", "released", "candidate", "withdrawn", "released", "candidate", "released" };
                released[name] = versions.Where((v, i) => states[i] == "released").ToList();
                string current = _Random.Pick(released[name]);
                if (name == moved)
                {
                    wrong = versions[3];
                    right = same ? versions[4] : versions[1];
                    current = right;
                }
                Service(name)["version"] = current;
                foreach (int i in _Random.Shuffle(Enumerable.Range(0, versions.Count))) sb.Append("| ").Append(name).Append(" | ").Append(versions[i]).Append(" | ").Append(states[i]).Append(" |\n");
            }
            RetryTopic topic = Topic("versions", sb.ToString(), moved, "version", Text(wrong), Text(right));
            foreach (string name in _Names)
                topic.Rules.Add(Rule(ToolRuleEnum.FieldIn, "services." + name + ".version", name + " {value} cannot be downloaded", released[name].Select(Text)));
        }

        private string Version(int major, int minor)
        {
            return AgentKit.N(major) + "." + AgentKit.N(minor) + "." + AgentKit.N(_Random.Next(5));
        }

        private void Ports()
        {
            bool lowest = _Random.Next(2) == 0;
            bool firstKeeps = _Random.Next(2) == 0;
            int first = 100 * _Random.Range(41, 92);
            int last = first + _PortCount - 1;
            List<int> all = Enumerable.Range(first, _PortCount).ToList();
            // The end of the range where the search begins is partly taken, so the first try is not always right.
            List<int> inOrder = lowest ? all : all.AsEnumerable().Reverse().ToList();
            List<int> reserved = new List<int> { inOrder[_Random.Next(3)], inOrder[_Random.Range(4, 12)] };
            List<string> pair = _Random.Sample(_Names, 2).OrderBy(n => n, StringComparer.Ordinal).ToList();
            string keeps = firstKeeps ? pair[0] : pair[1];
            string moves = firstKeeps ? pair[1] : pair[0];
            List<int> free = inOrder.Where(p => !reserved.Contains(p)).ToList();
            List<string> others = _Names.Where(n => n != moves).ToList();
            List<int> taken = new List<int> { free[0] };
            taken.AddRange(_Random.Sample(free.Skip(1).Take(12).ToList(), others.Count - 1));
            taken = _Random.Shuffle(taken);
            for (int i = 0; i < others.Count; i++) Service(others[i])["port"] = taken[i];
            int right = free.First(p => !taken.Contains(p));
            Service(moves)["port"] = right;
            int wrong = taken[others.IndexOf(keeps)];
            string document = "# Ports\n\nEvery service has a port of its own, from " + AgentKit.N(first) + " to " + AgentKit.N(last) + ". The ports " + AgentKit.N(reserved.Min()) + " and " + AgentKit.N(reserved.Max()) + " belong to the monitoring.\n\n"
                + "If two services have the same port, the service whose name comes " + (firstKeeps ? "first" : "last") + " in the alphabet keeps it. The other one gets the "
                + (lowest ? "lowest" : "highest") + " port of the range that no service in the manifest has and that does not belong to the monitoring.\n";
            RetryTopic topic = Topic("ports", document, moves, "port", AgentKit.N(wrong), AgentKit.N(right));
            topic.Rules.Add(Rule(ToolRuleEnum.FieldUnique, "services.*.port", "port {value} is used twice", null));
            topic.Rules.Add(Rule(ToolRuleEnum.FieldNotIn, "services.*.port", "the monitoring already listens on port {value}", reserved.Select(p => AgentKit.N(p))));
            ToolRule range = Rule(ToolRuleEnum.FieldRange, "services.*.port", "port {value} is not open in the firewall", null);
            range.Min = first;
            range.Max = last;
            topic.Rules.Add(range);
        }

        private void Teams()
        {
            List<string> teams = _Random.Sample(AgencyKit.Teams, 8);
            List<string> current = teams.Take(5).ToList();
            List<string> gone = teams.Skip(5).ToList();
            // The first of them went to the second, which is gone too.
            Dictionary<string, string> successors = new Dictionary<string, string>(StringComparer.Ordinal) { { gone[0], gone[1] }, { gone[1], current[0] }, { gone[2], current[1] } };
            string moved = _Random.Pick(_Names);
            string wrong = gone[_Random.Next(3) == 0 ? 2 : 0];
            string right = successors[wrong];
            while (successors.ContainsKey(right)) right = successors[right];
            foreach (string name in _Names) Service(name)["team"] = name == moved ? right : _Random.Pick(current);
            StringBuilder sb = new StringBuilder("# Teams\n\nThese teams look after services: ").Append(String.Join(", ", current.OrderBy(t => t, StringComparer.Ordinal))).Append(".\n\n")
                .Append("These teams were closed. All services of a closed team went to its successor, and on to the next one if the successor was closed as well.\n\n| Closed team | Successor |\n|---|---|\n");
            foreach (string team in gone.OrderBy(t => t, StringComparer.Ordinal)) sb.Append("| ").Append(team).Append(" | ").Append(successors[team]).Append(" |\n");
            RetryTopic topic = Topic("teams", sb.ToString(), moved, "team", Text(wrong), Text(right));
            topic.Rules.Add(Rule(ToolRuleEnum.FieldIn, "services.*.team", "nobody answers the phone of team {value}", current.Select(Text)));
        }

        private void Memory(List<string> groups)
        {
            bool up = _Random.Next(2) == 0;
            Dictionary<string, List<int>> sizes = new Dictionary<string, List<int>>(StringComparer.Ordinal);
            foreach (string group in groups) sizes[group] = _Random.Sample(_Sizes, 5).OrderBy(s => s).ToList();
            string moved = _Random.Pick(_Names);
            foreach (string name in _Names) Service(name)["memory_mb"] = _Random.Pick(sizes[(string)Service(name)["nodes"]!]);
            List<int> own = sizes[(string)Service(moved)["nodes"]!];
            int gap = _Random.Next(own.Count - 1);
            int low = own[gap];
            int high = own[gap + 1];
            // Best a size that another group has, so the wrong row of the table looks right.
            List<int> between = sizes.Values.SelectMany(s => s).Where(s => s > low && s < high).Distinct().OrderBy(s => s).ToList();
            int wrong = between.Count > 0 ? _Random.Pick(between) : (low + high) / 2;
            int right = up ? high : low;
            Service(moved)["memory_mb"] = right;
            StringBuilder sb = new StringBuilder("# Memory\n\nThe nodes of a group have slots of fixed sizes, in MB. A service may only ask for a size that its group (`nodes` in the manifest) has:\n\n| Nodes | Sizes |\n|---|---|\n");
            foreach (string group in groups) sb.Append("| ").Append(group).Append(" | ").Append(String.Join(", ", sizes[group].Select(s => AgentKit.N(s)))).Append(" |\n");
            sb.Append("\nA service that asks for another amount gets the next ").Append(up ? "larger" : "smaller").Append(" size of its group. The group itself stays.\n");
            RetryTopic topic = Topic("memory", sb.ToString(), moved, "memory_mb", AgentKit.N(wrong), AgentKit.N(right));
            foreach (string name in _Names)
                topic.Rules.Add(Rule(ToolRuleEnum.FieldIn, "services." + name + ".memory_mb", name + " finds no slot of {value} MB on its nodes", sizes[(string)Service(name)["nodes"]!].Select(s => AgentKit.N(s))));
        }

        private void Copies(List<string> groups)
        {
            bool up = _Random.Next(2) == 0;
            List<int> counts = _Random.Sample(new List<int> { 2, 3, 4, 5 }, groups.Count);
            Dictionary<string, int> zones = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < groups.Count; i++) zones[groups[i]] = counts[i];
            string moved = _Random.Pick(_Names);
            foreach (string name in _Names) Service(name)["copies"] = zones[(string)Service(name)["nodes"]!] * _Random.Range(1, 3);
            int zone = zones[(string)Service(moved)["nodes"]!];
            int times = _Random.Range(1, 3);
            int wrong = zone * times + _Random.Range(1, zone - 1);
            int right = zone * (up ? times + 1 : times);
            Service(moved)["copies"] = right;
            StringBuilder sb = new StringBuilder("# Copies\n\nThe copies of a service are spread over the zones of its nodes. Every zone gets the same number of copies, and at least one.\n\n| Nodes | Zones |\n|---|---|\n");
            foreach (string group in groups) sb.Append("| ").Append(group).Append(" | ").Append(AgentKit.N(zones[group])).Append(" |\n");
            sb.Append("\nIf the number of copies does not fit, take the next ").Append(up ? "higher" : "lower").Append(" number that does.\n");
            RetryTopic topic = Topic("copies", sb.ToString(), moved, "copies", AgentKit.N(wrong), AgentKit.N(right));
            foreach (string name in _Names)
            {
                int z = zones[(string)Service(name)["nodes"]!];
                topic.Rules.Add(Rule(ToolRuleEnum.FieldIn, "services." + name + ".copies", "the zones of " + name + " would get different numbers of its {value} copies", Enumerable.Range(1, _MaxCopies / z).Select(n => AgentKit.N(n * z))));
            }
        }

        // A service that nothing needs comes too early: after one of the services it needs, but not after the other.
        private void Steps()
        {
            List<string> order = _Random.Shuffle(_Names);
            string moved = order[order.Count - 1];
            Dictionary<string, int> steps = new Dictionary<string, int>(StringComparer.Ordinal) { { order[0], 1 } };
            Dictionary<string, List<string>> needs = new Dictionary<string, List<string>>(StringComparer.Ordinal) { { order[0], new List<string>() } };
            for (int i = 1; i < order.Count - 1; i++)
            {
                List<string> needed = i == 1 ? new List<string> { order[0] } : _Random.Sample(order.Take(i).ToList(), _Random.Range(0, 2));
                needs[order[i]] = needed;
                steps[order[i]] = (needed.Count < 1 ? 0 : needed.Max(n => steps[n])) + _Random.Range(1, 2);
            }
            string latest = steps.OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal).First().Key;
            string early = _Random.Pick(steps.Where(s => s.Value < steps[latest]).Select(s => s.Key).OrderBy(s => s, StringComparer.Ordinal).ToList());
            needs[moved] = _Random.Shuffle(new List<string> { latest, early });
            int right = steps[latest] + 1;
            int wrong = _Random.Range(steps[early] + 1, steps[latest]);
            steps[moved] = right;
            foreach (string name in _Names)
            {
                Service(name)["step"] = steps[name];
                JsonArray list = new JsonArray();
                foreach (string n in needs[name]) list.Add((JsonNode?)JsonValue.Create(n));
                Service(name)["needs"] = list;
            }
            RetryTopic topic = Topic("steps", "# Steps\n\nThe services of a release start in steps, step 1 first. A service must start in a later step than every service in its `needs`. Steps between them may stay empty.\n\n"
                + "If a service starts too early, only this service moves. It moves to the step right after the last step of the services that it needs.\n", moved, "step", AgentKit.N(wrong), AgentKit.N(right));
            foreach (string name in _Names.Where(n => needs[n].Count > 0))
            {
                string last = needs[name].OrderByDescending(n => steps[n]).ThenBy(n => n, StringComparer.Ordinal).First();
                ToolRule rule = Rule(ToolRuleEnum.FieldRange, "services." + name + ".step", name + " starts in step {value} and gets no answer from " + last, null);
                rule.Min = steps[last] + 1;
                topic.Rules.Add(rule);
            }
        }
    }
}

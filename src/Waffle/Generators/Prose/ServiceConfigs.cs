namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Agency;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// A small repository with one JSON file of settings for each service.
    /// </summary>
    internal sealed class ServiceConfigs
    {
        private static readonly IReadOnlyList<KeyValuePair<string, int[]>> _Settings = new List<KeyValuePair<string, int[]>>
        {
            new KeyValuePair<string, int[]>("request_timeout_seconds", new int[] { 10, 15, 20, 25, 30, 40, 45, 60, 75, 90 }),
            new KeyValuePair<string, int[]>("max_connections", new int[] { 40, 50, 60, 80, 100, 120, 150, 180, 200, 250 }),
            new KeyValuePair<string, int[]>("cache_ttl_minutes", new int[] { 5, 10, 15, 20, 30, 45, 60, 90, 120, 180 }),
            new KeyValuePair<string, int[]>("retry_limit", new int[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 }),
            new KeyValuePair<string, int[]>("batch_size", new int[] { 50, 100, 150, 200, 250, 300, 400, 500, 600, 800 }),
            new KeyValuePair<string, int[]>("queue_length", new int[] { 500, 800, 1000, 1200, 1500, 2000, 2500, 3000, 4000, 5000 }),
            new KeyValuePair<string, int[]>("worker_count", new int[] { 2, 3, 4, 6, 8, 10, 12, 14, 16, 20 }),
            new KeyValuePair<string, int[]>("upload_limit_mb", new int[] { 8, 10, 16, 20, 25, 32, 40, 50, 64, 100 })
        };

        private readonly List<string> _Services;
        private readonly Dictionary<string, Dictionary<string, string>> _Values = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        internal ServiceConfigs(SeededRandom random, int services)
        {
            Guard.NotNull(random, nameof(random));
            _Services = random.Sample(AgencyKit.ServicePrefixes, Math.Clamp(services, 1, AgencyKit.ServicePrefixes.Count)).Select(p => p + "-" + random.Pick(AgencyKit.ServiceSuffixes)).ToList();
            foreach (string service in _Services)
            {
                Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (KeyValuePair<string, int[]> s in _Settings) values[s.Key] = CaseKit.I(random.Pick(s.Value));
                values["log_level"] = "info";
                _Values[service] = values;
            }
        }

        internal const string LogLevel = "log_level";

        internal List<string> Services
        {
            get { return _Services; }
        }

        // Names of the settings that hold a number.
        internal static List<string> Names
        {
            get { return _Settings.Select(s => s.Key).ToList(); }
        }

        internal string Get(string service, string setting)
        {
            return _Values[service][setting];
        }

        internal void Set(string service, string setting, string value)
        {
            _Values[service][setting] = value;
        }

        // Values of a setting, all different from each other and from those given.
        internal static List<string> Others(SeededRandom random, string setting, int count, params string[] not)
        {
            return random.Shuffle(_Settings.First(s => s.Key == setting).Value.Select(v => CaseKit.I(v)).Where(v => !not.Contains(v))).Take(count).ToList();
        }

        internal static string Path(string service)
        {
            return "config/" + service + ".json";
        }

        // The repository as it is now.
        internal Dictionary<string, string> Files()
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "README.md", "# Service settings\n\nEach service reads its settings from config/<service>.json when it starts.\n" }
            };
            foreach (string service in _Services) ret[Path(service)] = Json(service, new Dictionary<string, string>());
            return ret;
        }

        // The file of a service, with some values replaced.
        internal string Json(string service, IReadOnlyDictionary<string, string> changed)
        {
            StringBuilder sb = new StringBuilder("{\n");
            List<string> names = _Values[service].Keys.ToList();
            for (int i = 0; i < names.Count; i++)
            {
                string? value;
                if (!changed.TryGetValue(names[i], out value)) value = _Values[service][names[i]];
                sb.Append("  \"").Append(names[i]).Append("\": ").Append(Literal(names[i], value)).Append(i + 1 < names.Count ? ",\n" : "\n");
            }
            return sb.Append("}\n").ToString();
        }

        internal static string Literal(string setting, string value)
        {
            return setting == LogLevel ? "\"" + value + "\"" : value;
        }
    }
}

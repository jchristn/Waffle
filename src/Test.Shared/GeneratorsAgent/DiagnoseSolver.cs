namespace Test.Shared.GeneratorsAgent
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Solves an agency.diagnose case from its prompt and files alone, without the code of the generator. Proves that the
    /// case has one solution. Not thread safe.
    /// </summary>
    public sealed class DiagnoseSolver
    {
        private readonly string _Prompt;
        private readonly Dictionary<string, string> _Files;
        private readonly Dictionary<string, Dictionary<string, string>> _Configs = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        private readonly Dictionary<string, Dictionary<string, int>> _Approved = new Dictionary<string, Dictionary<string, int>>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> _Exceptions = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly string _Keyword;

        /// <summary>
        /// The setting that is wrong for the service in the report.
        /// </summary>
        public string Setting { get; private set; } = "";

        /// <summary>
        /// Path of the file that sets it.
        /// </summary>
        public string Source { get; private set; } = "";

        /// <summary>
        /// Path of the file of the service in the report.
        /// </summary>
        public string Service { get; private set; } = "";

        /// <summary>
        /// The wrong value.
        /// </summary>
        public int Wrong { get; private set; }

        /// <summary>
        /// The approved value.
        /// </summary>
        public int Right { get; private set; }

        /// <summary>
        /// Files from the service to the source, both included.
        /// </summary>
        public List<string> Trace { get; } = new List<string>();

        /// <summary>
        /// Instantiate and solve.
        /// </summary>
        /// <param name="prompt">Prompt. Not null.</param>
        /// <param name="files">Files. Not null.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        /// <exception cref="InvalidOperationException">The documents do not lead to one solution.</exception>
        public DiagnoseSolver(string prompt, Dictionary<string, string> files)
        {
            ArgumentNullException.ThrowIfNull(prompt);
            ArgumentNullException.ThrowIfNull(files);
            _Prompt = prompt;
            _Files = files;
            _Keyword = Regex.Match(files["docs/configuration.md"], "`(\\w+)` names the file that it is built on").Groups[1].Value;
            foreach (KeyValuePair<string, string> f in files.Where(x => !x.Key.EndsWith(".md", StringComparison.Ordinal))) _Configs[f.Key] = Parse(f.Value);
            ReadApproved(files["docs/approved-values.md"]);
            Solve();
        }

        /// <summary>
        /// The file text with another value for a setting.
        /// </summary>
        /// <param name="path">Path of a file that has the setting.</param>
        /// <param name="setting">Setting.</param>
        /// <param name="value">New value. Any value is valid.</param>
        /// <returns>Text.</returns>
        public string With(string path, string setting, int value)
        {
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(setting);
            return Regex.Replace(_Files[path], "(\"?" + setting + "\"?\\s*[:=]\\s*)[0-9]+", m => m.Groups[1].Value + value.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Paths of all files that set a setting.
        /// </summary>
        /// <param name="setting">Setting.</param>
        /// <returns>Paths.</returns>
        public List<string> SetIn(string setting)
        {
            ArgumentNullException.ThrowIfNull(setting);
            return _Configs.Where(c => c.Value.ContainsKey(setting)).Select(c => c.Key).ToList();
        }

        /// <summary>
        /// How many services have the wrong value.
        /// </summary>
        /// <returns>Count.</returns>
        public int Affected()
        {
            return Services().Count(s => Effective(s, Setting) != Expected(s, Setting));
        }

        /// <summary>
        /// Every change of one existing value to a value in the documents after which all services have approved values.
        /// </summary>
        /// <returns>Changes as path, setting and value.</returns>
        public List<string> WorkingChanges()
        {
            List<string> ret = new List<string>();
            foreach (string path in _Configs.Keys.ToList())
            {
                foreach (string setting in _Configs[path].Keys.Where(k => _Approved.ContainsKey(k)).ToList())
                {
                    string old = _Configs[path][setting];
                    foreach (int value in _Approved[setting].Values.Concat(_Exceptions.Values).Distinct())
                    {
                        _Configs[path][setting] = value.ToString(CultureInfo.InvariantCulture);
                        if (Services().All(s => _Approved.Keys.All(k => Effective(s, k) == Expected(s, k)))) ret.Add(path + " " + setting + " " + value);
                    }
                    _Configs[path][setting] = old;
                }
            }
            return ret;
        }

        /// <summary>
        /// Lines whose value is the same as without them, so that removing them would change nothing.
        /// </summary>
        /// <returns>Paths and settings.</returns>
        public List<string> UselessLines()
        {
            return _Configs.Where(c => c.Value.ContainsKey(_Keyword))
                .SelectMany(c => c.Value.Keys.Where(k => _Approved.ContainsKey(k) && Effective(c.Value[_Keyword], k) == Int32.Parse(c.Value[k], CultureInfo.InvariantCulture)).Select(k => c.Key + " " + k)).ToList();
        }

        /// <summary>
        /// Whether the wrong value explains the number in the report, given the description of the setting.
        /// </summary>
        /// <returns>True when it does.</returns>
        public bool ExplainsReport()
        {
            string report = Report();
            string description = Regex.Match(_Files["docs/settings.md"], "- `" + Setting + "`: (.*)").Groups[1].Value;
            double value = Wrong;
            if (description.Contains("milliseconds", StringComparison.Ordinal)) value /= 1000;
            else if (description.Contains("in hours", StringComparison.Ordinal)) value *= 3600;
            else if (description.Contains("in KB", StringComparison.Ordinal)) value /= 1024;
            else if (description.Contains("after the first attempt", StringComparison.Ordinal)) value += 1;
            else if (description.Contains("per second", StringComparison.Ordinal)) value *= 60;
            // The last one, because a report can also name a status code.
            Match seen = Regex.Matches(report, "\\b([0-9]+) (\\w+)").Last();
            string unit = seen.Groups[2].Value;
            double scale = unit == "minutes" ? 60 : unit == "hours" ? 3600 : unit == "days" ? 86400 : 1;
            return Math.Abs(value / scale - Int32.Parse(seen.Groups[1].Value, CultureInfo.InvariantCulture)) < 1e-9;
        }

        /// <summary>
        /// The quoted report.
        /// </summary>
        /// <returns>Text.</returns>
        public string Report()
        {
            return Regex.Match(_Prompt, "\"([^\"]+)\"").Groups[1].Value;
        }

        private void Solve()
        {
            List<string> named = Services().Where(s => Regex.IsMatch(Report(), "(?<![\\w-])" + Regex.Escape(_Configs[s]["name"]) + "(?![\\w-])")).ToList();
            if (named.Count != 1) throw new InvalidOperationException("The report names " + named.Count + " services.");
            Service = named[0];
            List<string> bad = _Approved.Keys.Where(k => Effective(Service, k) != Expected(Service, k)).ToList();
            if (bad.Count != 1) throw new InvalidOperationException(bad.Count + " settings of the service are not approved.");
            Setting = bad[0];
            string at = Service;
            Trace.Add(at);
            while (!_Configs[at].ContainsKey(Setting))
            {
                at = _Configs[at][_Keyword];
                Trace.Add(at);
            }
            Source = at;
            Wrong = Effective(Service, Setting);
            Right = Expected(Service, Setting);
        }

        private List<string> Services()
        {
            return _Configs.Where(c => c.Value.ContainsKey("name")).Select(c => c.Key).ToList();
        }

        private int Effective(string path, string setting)
        {
            string at = path;
            while (!_Configs[at].ContainsKey(setting)) at = _Configs[at][_Keyword];
            return Int32.Parse(_Configs[at][setting], CultureInfo.InvariantCulture);
        }

        private int Expected(string service, string setting)
        {
            int own;
            if (_Exceptions.TryGetValue(_Configs[service]["name"] + " " + setting, out own)) return own;
            string parent = _Configs[service][_Keyword];
            string kind = parent.Substring(parent.LastIndexOf('/') + 1).Split('.')[0];
            return _Approved[setting][kind];
        }

        private void ReadApproved(string text)
        {
            List<List<string>> rows = text.Split('\n').Where(l => l.StartsWith('|') && !l.StartsWith("|--", StringComparison.Ordinal)).Select(l => l.Trim('|').Split('|').Select(x => x.Trim(' ', '`')).ToList()).ToList();
            foreach (List<string> row in rows.Skip(1))
            {
                _Approved[row[0]] = new Dictionary<string, int>(StringComparer.Ordinal);
                for (int i = 1; i < row.Count; i++) _Approved[row[0]][rows[0][i]] = Int32.Parse(row[i], CultureInfo.InvariantCulture);
            }
            foreach (Match m in Regex.Matches(text, "- ([\\w-]+): `(\\w+)` is ([0-9]+)")) _Exceptions[m.Groups[1].Value + " " + m.Groups[2].Value] = Int32.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        }

        // All three formats have one name and one value on a line.
        private static Dictionary<string, string> Parse(string text)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in text.Split('\n'))
            {
                Match m = Regex.Match(line, "^\\s*\"?(\\w+)\"?\\s*[:=]\\s*\"?([^\",]+)\"?,?$");
                if (m.Success) ret.Add(m.Groups[1].Value, m.Groups[2].Value);
            }
            return ret;
        }
    }
}

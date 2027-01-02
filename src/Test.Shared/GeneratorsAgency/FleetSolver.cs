namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Changes the services of an agency.batch case above level 1 by the rules of its request.
    /// </summary>
    internal static class FleetSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(string prompt, Dictionary<string, string> files)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(files, StringComparer.Ordinal);
            List<string> paths = files.Keys.Where(k => k.StartsWith("services/", StringComparison.Ordinal)).ToList();
            Match first = Regex.Match(prompt, @"Set `(\w+)` (?:to (\d+) )?in every service (?:of|that has) the region ([\w-]+?)(?: and also one of the tiers (\w+) and (\w+))?\.", RegexOptions.None, _Timeout);
            if (!first.Success) throw new InvalidOperationException("no rule in: " + prompt);
            string field = first.Groups[1].Value;
            List<string> todo = paths.Where(p => Value(files[p], "region") == first.Groups[3].Value && (!first.Groups[4].Success || Value(files[p], "tier") == first.Groups[4].Value || Value(files[p], "tier") == first.Groups[5].Value)).ToList();
            if (prompt.Contains("every service that one of those needs", StringComparison.Ordinal))
                for (int i = 0; i < todo.Count; i++)
                    foreach (string name in Value(files[todo[i]], "needs").Split(", ", StringSplitOptions.RemoveEmptyEntries))
                    {
                        string path = paths.First(p => Value(files[p], "name") == name);
                        if (!todo.Contains(path)) todo.Add(path);
                    }
            List<string> changed = new List<string>();
            foreach (string path in todo.Where(p => Value(files[p], "frozen") != "yes"))
            {
                string tier = Value(files[path], "tier");
                if (tier.Length < 1) tier = Value(files["profiles/" + Value(files[path], "profile") + ".yaml"], "tier");
                string value = first.Groups[2].Success ? first.Groups[2].Value : Regex.Match(files["docs/tiers.md"], @"\| " + tier + @" \| (\d+) \|", RegexOptions.None, _Timeout).Groups[1].Value;
                string limit = Value(files[path], "limit");
                if (limit.Length > 0 && Int32.Parse(limit, CultureInfo.InvariantCulture) < Int32.Parse(value, CultureInfo.InvariantCulture)) value = limit;
                if (Value(files[path], field) == value) continue;
                ret[path] = Regex.Replace(files[path], @"(?<=\b" + field + @"""?\s*[:=]\s*)\d+", value, RegexOptions.None, _Timeout);
                changed.Add(Value(files[path], "name"));
            }
            ret["CHANGES.md"] = String.Concat(changed.OrderBy(c => c, StringComparer.Ordinal).Select(c => c + "\n"));
            return ret;
        }

        private static string Value(string text, string field)
        {
            Match m = Regex.Match(text, @"^\s*""?" + field + @"""?\s*[:=]\s*""?(.*?)""?,?$", RegexOptions.Multiline, _Timeout);
            return m.Success ? m.Groups[1].Value : "";
        }
    }
}

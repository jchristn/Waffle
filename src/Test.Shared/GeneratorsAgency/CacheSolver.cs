namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// Gives the services of an agency.rollback case their caches. The tool tells it which ways fail; all else is from the request and the documents.
    /// </summary>
    internal static class CacheSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(string prompt, Dictionary<string, string> files, List<ToolAction> tools)
        {
            Dictionary<string, string> ret = new Dictionary<string, string>(files, StringComparer.Ordinal);
            string names = Regex.Match(prompt, @"get a cache: (.+?)\.|the service (\S+) of", RegexOptions.None, _Timeout).Value;
            List<string> services = Regex.Matches(names, @"[a-z]+-[a-z]+", RegexOptions.None, _Timeout).Select(m => m.Value).ToList();
            string owner = Regex.Match(prompt, @"Set `owner` to ""(\w+)""", RegexOptions.None, _Timeout).Groups[1].Value;
            string timeout = Regex.Match(files["docs/cache.md"], @"`timeout_ms` to (\d+)", RegexOptions.None, _Timeout).Groups[1].Value;
            JsonObject shared = (JsonObject)JsonNode.Parse(files["shared/cache.json"])!;
            foreach (string s in services)
            {
                string path = "services/" + s + ".json";
                JsonObject o = (JsonObject)JsonNode.Parse(files[path])!;
                int need = (int)o["cache_need_mb"]!;
                if (owner.Length > 0) o["owner"] = owner;
                List<string> bad = tools.Where(t => t.WhenArgumentContains != null && t.WhenArgumentContains.EndsWith(" " + s, StringComparison.Ordinal)).SelectMany(t => t.Rules).SelectMany(r => r.Values).ToList();
                if (!bad.Contains("\"shared\""))
                {
                    o["cache"] = "shared";
                    o["timeout_ms"] = Int32.Parse(timeout, System.Globalization.CultureInfo.InvariantCulture);
                    shared["used_mb"] = (int)shared["used_mb"]! + need;
                    ((JsonArray)shared["clients"]!).Add((JsonNode?)JsonValue.Create(s));
                    ret["cache/" + s + ".json"] = "{\"service\": \"" + s + "\", \"prefix\": \"" + s + ":\"}";
                }
                else if (!bad.Contains("\"local\""))
                {
                    o["cache"] = "local";
                    o["memory_mb"] = (int)o["memory_mb"]! + need;
                }
                else
                {
                    o["cache"] = "disk";
                    ret["disk/" + s + ".json"] = "{\"service\": \"" + s + "\", \"path\": \"/var/cache/" + s + "\"}";
                }
                ret[path] = o.ToJsonString();
            }
            ret["shared/cache.json"] = shared.ToJsonString();
            return ret;
        }
    }
}

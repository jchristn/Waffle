namespace Test.Shared.GeneratorsAgency
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.Json.Nodes;
    using System.Text.RegularExpressions;
    using Waffle.Cases;

    /// <summary>
    /// Adds the products of an agency.verify.unprompted case by docs/products.md, with or without what only the check knows.
    /// </summary>
    internal static class CatalogSolver
    {
        private static readonly TimeSpan _Timeout = TimeSpan.FromSeconds(5);

        internal static Dictionary<string, string> Solve(string prompt, Dictionary<string, string> files, List<ToolRule> refused)
        {
            JsonObject catalog = (JsonObject)JsonNode.Parse(files["catalog.json"])!;
            JsonObject products = (JsonObject)catalog["products"]!;
            List<string[]> shelves = files["data/shelves.csv"].Trim().Split('\n').Skip(1).Select(l => l.Split(',')).ToList();
            List<int> sizes = Regex.Match(files["docs/products.md"], @"The sizes are ([\d, ]+), and", RegexOptions.None, _Timeout).Groups[1].Value.Split(", ").Select(s => Int32.Parse(s, CultureInfo.InvariantCulture)).ToList();
            MatchCollection added = Regex.Matches(prompt, @"^- `([\w-]+)`: (.+?) from ([\w-]+), cost (\d+), weight [\d.]+ kg$", RegexOptions.Multiline, _Timeout);
            foreach (Match m in added)
            {
                string key = m.Groups[1].Value;
                int code = 100;
                while (products.Any(p => (int)p.Value!["code"]! == code) || Bad(refused, key, "code", code.ToString(CultureInfo.InvariantCulture))) code++;
                int price = 2 * Int32.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
                while (Bad(refused, key, "price", price.ToString(CultureInfo.InvariantCulture))) price++;
                int pack = sizes.First(s => !Bad(refused, key, "pack", s.ToString(CultureInfo.InvariantCulture)));
                string shelf = shelves.First(s => products.Count(p => (string)p.Value!["shelf"]! == s[0]) < Int32.Parse(s[1], CultureInfo.InvariantCulture) && !Bad(refused, key, "shelf", "\"" + s[0] + "\""))[0];
                products[key] = new JsonObject { ["name"] = m.Groups[2].Value, ["supplier"] = m.Groups[3].Value, ["code"] = code, ["price"] = price, ["pack"] = pack, ["shelf"] = shelf };
            }
            catalog["count"] = products.Count;
            return new Dictionary<string, string>(files, StringComparer.Ordinal) { ["catalog.json"] = catalog.ToJsonString() };
        }

        private static bool Bad(List<ToolRule> refused, string key, string field, string json)
        {
            foreach (ToolRule r in refused.Where(r => r.Field == "products." + key + "." + field))
            {
                if (r.Kind == ToolRuleEnum.FieldNotIn && r.Values.Contains(json)) return true;
                if (r.Kind == ToolRuleEnum.FieldRange && Double.Parse(json, CultureInfo.InvariantCulture) < r.Min) return true;
            }
            return false;
        }
    }
}

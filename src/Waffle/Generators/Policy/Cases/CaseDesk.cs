namespace Waffle.Generators.Policy.Cases
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Tools;

    /// <summary>
    /// What the desks of the policy templates with computed outcomes share: tools on records, numbered rules and the
    /// checks of the records at the end.
    /// </summary>
    internal static class CaseDesk
    {
        internal const string Text = "{\"type\":\"string\"}";
        internal const string Number = "{\"type\":\"number\"}";
        internal const string Whole = "{\"type\":\"integer\"}";

        internal static string Choice(params string[] values)
        {
            return "{\"type\":\"string\",\"enum\":[" + String.Join(",", values.Select(v => "\"" + v + "\"")) + "]}";
        }

        // A tool with its action. The properties are pairs of a name and a schema; all of them are required.
        internal static ToolAction Tool(ToolEnvironment env, string name, string description, ToolActionEnum kind, string path, params string[] properties)
        {
            List<string> names = properties.Where((p, i) => i % 2 == 0).ToList();
            string schema = "{\"type\":\"object\",\"properties\":{" + String.Join(",", names.Select((n, i) => "\"" + n + "\":" + properties[2 * i + 1])) + "},\"required\":[" + String.Join(",", names.Select(n => "\"" + n + "\"")) + "]}";
            env.CustomTools.Add(AgentKit.Custom(name, description, schema));
            ToolAction ret = new ToolAction { Tool = name, Kind = kind, Path = path };
            env.Actions.Add(ret);
            return ret;
        }

        internal static string Numbered(IEnumerable<string> rules)
        {
            StringBuilder sb = new StringBuilder();
            int n = 0;
            foreach (string rule in rules) sb.Append('\n').Append(++n).Append(". ").Append(rule);
            return sb.ToString();
        }

        internal static JsonArray Numbers(params int[] values)
        {
            return new JsonArray(values.Select(v => (JsonNode)JsonValue.Create(v)).ToArray());
        }

        // The records at the end: these files hold these values, and no other file differs from the start.
        internal static void Records(CaseInstance c, Dictionary<string, JsonObject> after)
        {
            List<KeyValuePair<string, string>> files = after.Select(a => new KeyValuePair<string, string>(a.Key, ToolsKit.Json(a.Value))).ToList();
            if (files.Count > 0) AgentKit.Grade(c, "checker", new CheckSpec { Id = "records", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(files) }, { "match", "fields" } } });
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "untouched", AllowedPaths = after.Keys.ToList() });
        }

        internal static CaseInstance Finish(GeneratorContext context, int level, string system, List<TurnScript> turns, ToolEnvironment env)
        {
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, system, turns, env);
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            // Enough for one call at a time, with every record read twice.
            c.ToolIterations = 80;
            return c;
        }
    }
}

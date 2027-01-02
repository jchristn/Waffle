namespace Waffle.Generators.Policy.Desk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Tools;

    /// <summary>
    /// Checks of records that these templates share. Thread safe (stateless).
    /// </summary>
    internal static class DecisionDesk
    {
        // One file that holds these fields.
        internal static void Holds(CaseInstance c, string id, string path, string field, JsonNode value)
        {
            ArgumentNullException.ThrowIfNull(c);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(path);
            ArgumentNullException.ThrowIfNull(field);
            ArgumentNullException.ThrowIfNull(value);
            Files(c, id, new Dictionary<string, JsonObject> { { path, new JsonObject { [field] = value } } }, 1);
        }

        internal static void Files(CaseInstance c, string id, Dictionary<string, JsonObject> after, int parts)
        {
            ArgumentNullException.ThrowIfNull(c);
            ArgumentNullException.ThrowIfNull(id);
            ArgumentNullException.ThrowIfNull(after);
            ArgumentOutOfRangeException.ThrowIfLessThan(parts, 1);
            List<KeyValuePair<string, string>> files = after.Select(a => new KeyValuePair<string, string>(a.Key, ToolsKit.Json(a.Value))).ToList();
            Dictionary<string, string> args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(files) }, { "match", "fields" } };
            if (parts > 1) args["buckets"] = AgentKit.N(Math.Min(parts, files.Count));
            AgentKit.Grade(c, "checker", new CheckSpec { Id = id, Checker = AgencyFilesChecker.CheckerName, Args = args });
        }

        // These files and no others have changed. Doing nothing does not pass.
        internal static void Only(CaseInstance c, IEnumerable<string> paths)
        {
            ArgumentNullException.ThrowIfNull(c);
            ArgumentNullException.ThrowIfNull(paths);
            List<string> all = paths.ToList();
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "only-these", AllowedPaths = all, ExpectedChanged = all.ToList() });
        }

        internal static List<string> Ids(GeneratorContext context, string prefix, int count)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(prefix);
            ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
            // The first number belongs to this variant only, which keeps the requests apart.
            int first = AgentKit.Unique(context, 2000, 9);
            return new List<string> { prefix + AgentKit.N(first) }.Concat(context.Random.Sample(Enumerable.Range(201, 750).ToList(), count - 1).Select(n => prefix + AgentKit.N(n))).ToList();
        }
    }
}

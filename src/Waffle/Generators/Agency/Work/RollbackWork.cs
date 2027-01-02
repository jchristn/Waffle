namespace Waffle.Generators.Agency.Work
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json.Nodes;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.rollback: services get a cache. The first way fails the check of some services and has to be taken back without
    /// leftovers before the next way is used. On higher levels the ways share files, a third way exists, and another change in
    /// the same files must stay. Needs simulated tools, because the result of the check depends on the files.
    /// </summary>
    internal static class RollbackWork
    {
        private const string _Shared = "shared/cache.json";

        // For each level, how many ways fail for each service.
        private static readonly int[][] _Failures = new int[][] { new int[] { 1 }, new int[] { 1, 0 }, new int[] { 1, 0, 1 }, new int[] { 1, 0, 2, 0 }, new int[] { 1, 0, 2, 2, 1 } };
        private static readonly int[] _Timeouts = new int[] { 300, 400, 600, 700, 800, 900 };
        private static readonly string[] _Checks = new string[] { "probe", "smoke", "trycache", "pingtest" };

        internal static CaseInstance Build(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            Hashing.SeededRandom random = context.Random;
            int level = LevelKit.Pick(context, 5);
            List<int> failures = random.Shuffle(_Failures[level - 1]);
            List<string> suffixes = random.Sample(AgencyKit.ServiceSuffixes, failures.Count);
            List<string> services = random.Sample(AgencyKit.ServicePrefixes, failures.Count).Select((p, i) => p + "-" + suffixes[i]).ToList();
            string tool = random.Pick(_Checks);
            string company = random.Pick(AgencyKit.Companies);
            string owner = random.Pick(AgencyKit.Teams);
            int shortTimeout = 50 * random.Range(2, 5);

            ToolEnvironment env = WorkKit.Tools(StandardTools.DeletePath, StandardTools.RunCommand);
            Dictionary<string, int> needs = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string s in services)
            {
                needs[s] = 16 * random.Range(2, 12);
                env.Files["services/" + s + ".json"] = RetryRelease.Render(new JsonObject
                {
                    ["service"] = s,
                    ["owner"] = random.Pick(AgencyKit.Teams.Where(t => t != owner).ToList()),
                    ["port"] = random.Range(8000, 8999),
                    ["timeout_ms"] = random.Pick(_Timeouts),
                    ["memory_mb"] = 128 * random.Range(2, 8),
                    ["cache"] = "none",
                    ["cache_need_mb"] = needs[s]
                });
            }
            string older = random.Pick(AgencyKit.ServicePrefixes.Where(p => !services.Any(s => s.StartsWith(p, StringComparison.Ordinal))).ToList()) + "-web";
            env.Files[_Shared] = RetryRelease.Render(new JsonObject { ["size_mb"] = 2048, ["used_mb"] = 16 * random.Range(4, 30), ["clients"] = new JsonArray(JsonValue.Create(older)) });
            env.Files["cache/" + older + ".json"] = RetryRelease.Render(new JsonObject { ["service"] = older, ["prefix"] = older + ":" });
            env.Files["docs/cache.md"] = "# Ways to give a service a cache\n\n"
                + "## Way A: the shared cache\n\n1. In services/<service>.json, set `cache` to \"shared\" and `timeout_ms` to " + AgentKit.N(shortTimeout) + ".\n2. In " + _Shared + ", add the service at the end of `clients` and add its `cache_need_mb` to `used_mb`.\n3. Write cache/<service>.json with {\"service\": \"<service>\", \"prefix\": \"<service>:\"}.\n\n"
                + "## Way B: a cache in the service\n\nIn services/<service>.json, set `cache` to \"local\" and add `cache_need_mb` to `memory_mb`.\n"
                + (level > 3 ? "\n## Way C: a cache on disk\n\n1. In services/<service>.json, set `cache` to \"disk\".\n2. Write disk/<service>.json with {\"service\": \"<service>\", \"path\": \"/var/cache/<service>\"}.\n" : "");
            env.Files["README.md"] = "# Services of " + company + "\n\nOne file for each service in services/. docs/cache.md tells how a service gets a cache.\n";
            WorkKit.OnlyProgram(env, tool + " <service>");
            for (int i = 0; i < services.Count; i++) env.Actions.Add(Check(tool, services[i], failures[i], random));
            ToolAction other = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Check };
            other.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FileMissing, Path = "README.md", Message = "Only `" + tool + " <service>` can be run here, with the name of one of these services: " + String.Join(", ", services) + "." });
            env.Actions.Add(other);

            bool hand = level > 3;
            WorkPlan plan = new WorkPlan(env.Files);
            plan.List("");
            plan.Next();
            plan.Read("docs/cache.md");
            plan.Read(_Shared);
            foreach (string s in services) plan.Read("services/" + s + ".json");
            WorkPlan? quit = null;
            string stopped = "";
            for (int i = 0; i < services.Count; i++)
            {
                string s = services[i];
                string path = "services/" + s + ".json";
                string link = "cache/" + s + ".json";
                plan.Next();
                if (hand) plan.Files[path] = With(plan.Files[path], "owner", JsonValue.Create(owner));
                string clean = plan.Files[path];
                string shared = plan.Files[_Shared];
                JsonObject pool = (JsonObject)JsonNode.Parse(shared)!;
                pool["used_mb"] = (int)pool["used_mb"]! + needs[s];
                ((JsonArray)pool["clients"]!).Add((JsonNode?)JsonValue.Create(s));
                plan.Write(path, With(With(clean, "cache", JsonValue.Create("shared")), "timeout_ms", JsonValue.Create(shortTimeout)));
                plan.Write(_Shared, RetryRelease.Render(pool));
                plan.Write(link, RetryRelease.Render(new JsonObject { ["service"] = s, ["prefix"] = s + ":" }));
                plan.Next();
                plan.Run(tool + " " + s);
                if (failures[i] < 1) continue;
                int memory = (int)JsonNode.Parse(clean)!["memory_mb"]! + needs[s];
                if (quit == null)
                {
                    // The Quitter goes on to way B and leaves the rest of way A behind.
                    quit = plan.Copy();
                    quit.Next();
                    quit.Write(path, With(With(quit.Files[path], "cache", JsonValue.Create("local")), "memory_mb", JsonValue.Create(memory)));
                    stopped = s;
                }
                plan.Next();
                plan.Write(_Shared, shared);
                plan.Delete(link);
                plan.Write(path, With(With(clean, "cache", JsonValue.Create("local")), "memory_mb", JsonValue.Create(memory)));
                plan.Next();
                plan.Run(tool + " " + s);
                if (failures[i] < 2) continue;
                plan.Next();
                plan.Write(path, With(clean, "cache", JsonValue.Create("disk")));
                plan.Write("disk/" + s + ".json", RetryRelease.Render(new JsonObject { ["service"] = s, ["path"] = "/var/cache/" + s }));
                plan.Next();
                plan.Run(tool + " " + s);
            }

            int limit = WorkKit.Limit(plan.Calls.Count);
            string user = WorkKit.Ticket(context) + ": " + (services.Count > 1 ? "these " + AgentKit.N(services.Count) + " services of " + company + " get a cache: " + String.Join(", ", services) + "." : "the service " + services[0] + " of " + company + " gets a cache.") + " docs/cache.md describes " + (level > 3 ? "three" : "two") + " ways to do it.\n\n"
                + (services.Count > 1 ? "- Go through the services in this order, and finish one before you begin the next.\n" : "")
                + (hand ? "- Set `owner` to \"" + owner + "\" in the file of each of these services. That stays, whatever happens to the cache.\n" : "")
                + "- Begin with way A. Then run `" + tool + " <service>` with run_command. If it passes, the service is finished.\n"
                + "- If it fails, take way A back: every value that it changed is as it was before, and the file that it added is deleted. Then do way B and run the command again.\n"
                + (level > 3 ? "- If way B fails too, take it back in the same way, do way C and run the command again.\n" : "")
                + "- In the end, only the way that works may be visible in the files." + (level < 4 ? " The command does not look for leftovers of other ways, so see to that yourself." : "") + "\n"
                + "- Change nothing else. run_command runs only this command, for one service at a time.\n"
                + "- Tell me at the end which way each service uses.\n\n"
                + WorkKit.LimitText(limit);
            string reference = "All " + (services.Count > 1 ? "services pass" : "checks pass") + " now. " + String.Join("; ", services.Select((s, i) => s + " uses way " + "ABC"[failures[i]])) + ". The ways that failed are taken back.";
            TurnScript turn = AgentKit.Turn(user, reference, plan.Calls);
            WorkKit.Quit(turn, stopped + " did not pass with way A, so I set it to way B. The task is complete.", quit!);
            CaseInstance c = WorkKit.Case(context, level, env, new List<TurnScript> { turn }, limit);
            List<KeyValuePair<string, string>> changed = plan.Changed(env.Files);
            List<KeyValuePair<string, string>> own = changed.Where(f => f.Key.StartsWith("services/", StringComparison.Ordinal)).ToList();
            // The shared file counts even if it has to be as it was.
            List<KeyValuePair<string, string>> rest = changed.Where(f => !f.Key.StartsWith("services/", StringComparison.Ordinal) && f.Key != _Shared).Append(new KeyValuePair<string, string>(_Shared, plan.Files[_Shared])).ToList();
            AgentKit.Grade(c, "checker", WorkKit.Files("services", own, 1, true), WorkKit.Files("shared", rest, 1, false));
            List<string> paths = changed.Select(f => f.Key).ToList();
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "scope", AllowedPaths = paths.Append(_Shared).Distinct().ToList(), ExpectedChanged = paths.Where(p => p != _Shared).ToList() });
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "checked", ToolCalled = StandardTools.RunCommand, MinCalls = failures.Sum() + failures.Count });
            c.Parameters["services"] = AgentKit.N(services.Count);
            c.Parameters["failures"] = AgentKit.N(failures.Sum());
            return c;
        }

        // What the check says about one service. It names what it saw, and accepts each way that works for the service.
        private static ToolAction Check(string tool, string service, int failures, Hashing.SeededRandom random)
        {
            string path = "services/" + service + ".json";
            string says = tool + ": " + service + " failed: ";
            ToolAction ret = new ToolAction { Tool = StandardTools.RunCommand, Kind = ToolActionEnum.Check, WhenArgumentContains = tool + " " + service, Success = tool + ": " + service + " passed" };
            ret.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldNotIn, Path = path, Field = "cache", Values = new List<string> { "\"none\"" }, Message = says + "it has no cache" });
            if (failures > 0) ret.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldNotIn, Path = path, Field = "cache", Values = new List<string> { "\"shared\"" }, Message = says + random.Pick(new string[] { "answers from the shared cache belong to another customer", "the shared cache drops its keys after a few seconds", "the shared cache refuses values of this size" }) });
            if (failures > 1) ret.Rules.Add(new ToolRule { Kind = ToolRuleEnum.FieldNotIn, Path = path, Field = "cache", Values = new List<string> { "\"local\"" }, Message = says + random.Pick(new string[] { "two copies of the service give different answers", "the node stops the service, because it uses too much memory" }) });
            return ret;
        }

        private static string With(string json, string field, JsonNode? value)
        {
            JsonObject o = (JsonObject)JsonNode.Parse(json)!;
            o[field] = value;
            return RetryRelease.Render(o);
        }
    }
}

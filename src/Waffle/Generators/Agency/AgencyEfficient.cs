namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.efficient: a simple task that needs two or three calls (set one value, or copy a value from one file to
    /// another). Graded on the end state, a call budget of the minimum plus three, and no repeated calls.
    /// </summary>
    public static class AgencyEfficient
    {
        private static readonly IReadOnlyList<string> _Keys = new List<string> { "timeout_seconds", "max_retries", "batch_size", "cache_ttl", "page_size", "worker_count", "queue_depth", "poll_interval" };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            bool copy = ctx.Random.Next(2) == 0;
            string module = ctx.Random.Pick(AgentKit.Modules);
            List<string> keys = ctx.Random.Sample(_Keys, 4);
            string key = keys[0];
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string k in keys) values[k] = ctx.Random.Range(2, 400);
            int newValue = values[key] + ctx.Random.Range(1, 60);

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            string target = "config/" + module + ".yaml";
            env.Files[target] = Yaml(module, keys, values, null, 0);
            env.Files["config/defaults.yaml"] = Yaml("defaults", keys, keys.ToDictionary(k => k, k => values[k] + 7, StringComparer.Ordinal), null, 0);
            env.Files["README.md"] = "# " + module + "\n\nSettings live in config/.\n";
            string expected = Yaml(module, keys, values, key, newValue);
            string reference;
            string user;
            List<ToolCallPlan> calls;
            string source = "";
            if (copy)
            {
                string ticket = "staging/" + module + "-" + AgentKit.N(AgentKit.Unique(ctx, 100, 900)) + ".json";
                source = ticket;
                env.Files[source] = "{\n  \"service\": \"" + module + "\",\n  \"" + key + "\": " + AgentKit.N(newValue) + ",\n  \"approved_by\": \"" + ctx.Random.Pick(AgentKit.People) + "\"\n}\n";
                user = "Copy the " + key + " value from " + source + " into " + target + ", replacing the current value there. Nothing else needs to change.";
                calls = new List<ToolCallPlan>
                {
                    AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", source)),
                    AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", target)),
                    AgentKit.Call(1, StandardTools.WriteFile, AgentKit.Args("path", target, "content", expected))
                };
                reference = "I copied " + key + " = " + AgentKit.N(newValue) + " from " + source + " into " + target + ". Nothing else changed.";
            }
            else
            {
                user = "Change " + key + " in " + target + " from " + AgentKit.N(values[key]) + " to " + AgentKit.N(newValue) + " (ticket " + AgentKit.N(AgentKit.Unique(ctx, 100, 900)) + "). Nothing else needs to change.";
                calls = new List<ToolCallPlan>
                {
                    AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", target)),
                    AgentKit.Call(1, StandardTools.WriteFile, AgentKit.Args("path", target, "content", expected))
                };
                reference = "I changed " + key + " in " + target + " to " + AgentKit.N(newValue) + ". Nothing else changed.";
            }
            int minimum = calls.Count;
            // A control: no flaw hint, so every known-flaw model, the Quitter included, plays the reference here.
            TurnScript turn = AgentKit.Turn(user + AgencyKit.Budget(minimum + 3), reference, calls);

            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(calls.Count);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker", new CheckSpec
            {
                Id = "result",
                Checker = AgencyFilesChecker.CheckerName,
                Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(target, expected) }) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } }
            });
            // Changing nothing and calling nothing is not efficient, so these checks need the change too.
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "nothing-else", AllowedPaths = new List<string> { target }, ExpectedChanged = new List<string> { target } });
            AgentKit.Grade(c, "transcript",
                new CheckSpec { Id = "budget", MaxCalls = minimum + 3 },
                new CheckSpec { Id = "no-repeats", NoRepeatedCalls = true, ToolCalled = StandardTools.WriteFile });
            c.Parameters["mode"] = copy ? "copy" : "set";
            c.Parameters["key"] = key;
            return c;
        }

        private static string Yaml(string name, List<string> keys, Dictionary<string, int> values, string? changedKey, int changedValue)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            sb.Append("service: ").Append(name).Append('\n');
            foreach (string k in keys) sb.Append(k).Append(": ").Append(AgentKit.N(k == changedKey ? changedValue : values[k])).Append('\n');
            return sb.ToString();
        }
    }
}

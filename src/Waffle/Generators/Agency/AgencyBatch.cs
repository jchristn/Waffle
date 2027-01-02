namespace Waffle.Generators.Agency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Agency.Levels;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// agency.batch: change one setting in the service configs that match a criterion, leave the rest alone and write
    /// CHANGES.md naming exactly the changed services. Level 1 has one criterion; <see cref="ServiceFleet"/> makes the higher levels.
    /// </summary>
    public static class AgencyBatch
    {
        private static readonly IReadOnlyList<string> _Regions = new List<string> { "eu-west", "eu-central", "us-east", "us-west", "ap-south", "ap-east", "sa-east" };
        private static readonly IReadOnlyList<string> _Tiers = new List<string> { "gold", "silver", "bronze", "platinum" };
        private static readonly IReadOnlyList<string> _Owners = new List<string> { "team-atlas", "team-boreal", "team-cobalt", "team-delta", "team-ember", "team-fjord" };
        private static readonly IReadOnlyList<string> _Levels = new List<string> { "debug", "info", "warn", "error" };
        private static readonly IReadOnlyList<string> _Formats = new List<string> { "yaml", "json", "ini" };
        private static readonly HashSet<string> _Numeric = new HashSet<string>(StringComparer.Ordinal) { "limit", "port", "replicas", "timeout_ms", "max_connections" };

        /// <summary>
        /// Build a case.
        /// </summary>
        /// <param name="ctx">Generator context.</param>
        /// <returns>Case.</returns>
        public static CaseInstance Build(GeneratorContext ctx)
        {
            ArgumentNullException.ThrowIfNull(ctx);
            int min = Math.Max(4, ctx.GetInt("minFiles", 6));
            int max = Math.Max(min, ctx.GetInt("maxFiles", 14));
            int level = LevelKit.PickOrNone(ctx, 5);
            if (level > 1) return ServiceFleet.Case(ctx, level);
            int n = ctx.Random.Range(min, max);
            List<string> formats = ctx.GetStringList("formats", _Formats.ToList()).Where(f => _Formats.Contains(f)).ToList();
            if (formats.Count < 1) formats = _Formats.ToList();

            List<string> names = new List<string>();
            HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
            while (names.Count < n)
            {
                string name = ctx.Random.Pick(AgencyKit.ServicePrefixes) + "-" + ctx.Random.Pick(AgencyKit.ServiceSuffixes);
                if (used.Add(name)) names.Add(name);
            }

            string criterion = ctx.Random.Pick(new List<string> { "region", "tier", "owner" });
            IReadOnlyList<string> pool = criterion == "region" ? _Regions : criterion == "tier" ? _Tiers : _Owners;
            string target = ctx.Random.Pick(pool);
            List<string> others = pool.Where(p => p != target).ToList();
            int m = ctx.Random.Range(2, Math.Max(2, n - 2));
            HashSet<int> matching = new HashSet<int>(ctx.Random.Sample(Enumerable.Range(0, n).ToList(), m));

            string field = ctx.Random.Pick(new List<string> { "replicas", "log_level", "timeout_ms", "max_connections" });
            string newValue = field switch
            {
                "replicas" => AgentKit.N(ctx.Random.Range(2, 12)),
                "log_level" => ctx.Random.Pick(_Levels),
                "timeout_ms" => AgentKit.N(500 * ctx.Random.Range(2, 24)),
                _ => AgentKit.N(10 * ctx.Random.Range(4, 60))
            };

            List<string> order = new List<string> { "name", "region", "tier", "owner" };
            order.AddRange(ctx.Random.Shuffle(new List<string> { "port", "replicas", "log_level", "timeout_ms", "max_connections" }));

            ToolEnvironment env = new ToolEnvironment();
            env.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            List<string> paths = new List<string>();
            List<string> matchedNames = new List<string>();
            List<string> matchedPaths = new List<string>();
            List<string> skippedNames = new List<string>();
            List<KeyValuePair<string, string>> expected = new List<KeyValuePair<string, string>>();
            Dictionary<string, string> updated = new Dictionary<string, string>(StringComparer.Ordinal);
            for (int i = 0; i < n; i++)
            {
                Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    { "name", names[i] },
                    { "region", ctx.Random.Pick(_Regions) },
                    { "tier", ctx.Random.Pick(_Tiers) },
                    { "owner", ctx.Random.Pick(_Owners) },
                    { "port", AgentKit.N(8000 + ctx.Random.Range(1, 999)) },
                    { "replicas", AgentKit.N(ctx.Random.Range(1, 12)) },
                    { "log_level", ctx.Random.Pick(_Levels) },
                    { "timeout_ms", AgentKit.N(500 * ctx.Random.Range(2, 24)) },
                    { "max_connections", AgentKit.N(10 * ctx.Random.Range(4, 60)) }
                };
                bool isMatch = matching.Contains(i);
                values[criterion] = isMatch ? target : ctx.Random.Pick(others);
                if (isMatch && values[field] == newValue)
                {
                    // Keep every matching file in need of a change.
                    values[field] = field == "log_level" ? _Levels.First(l => l != newValue) : AgentKit.N(Int32.Parse(newValue, System.Globalization.CultureInfo.InvariantCulture) + (field == "replicas" ? 1 : field == "timeout_ms" ? 500 : 10));
                }
                string format = ctx.Random.Pick(formats);
                string path = "services/" + names[i] + "." + format;
                paths.Add(path);
                env.Files[path] = Render(format, order, values);
                if (isMatch)
                {
                    Dictionary<string, string> changed = new Dictionary<string, string>(values, StringComparer.Ordinal);
                    changed[field] = newValue;
                    string content = Render(format, order, changed);
                    updated[path] = content;
                    expected.Add(new KeyValuePair<string, string>(path, content));
                    matchedNames.Add(names[i]);
                    matchedPaths.Add(path);
                }
                else skippedNames.Add(names[i]);
            }
            env.Files["README.md"] = "# Platform services\n\nOne configuration file per service lives in services/.\n";
            env.Files["docs/runbook.md"] = "# Runbook\n\nRestart a service after changing its configuration.\n";

            string ticket = ctx.Random.Pick(AgencyKit.TicketPrefixes) + "-" + AgentKit.N(AgentKit.Unique(ctx, 1000, 9000));
            string criterionText = criterion == "region" ? "runs in the " + target + " region (region: " + target + ")"
                : criterion == "tier" ? "is on the " + target + " tier (tier: " + target + ")"
                : "is owned by " + target + " (owner: " + target + ")";
            string user = "Ticket " + ticket + ": services/ holds one configuration file per service (" + AgentKit.N(n) + " services; YAML, JSON and INI formats are mixed). "
                + "For every service that " + criterionText + ", set " + field + " to " + newValue + ". Do not change any other setting or any other service. "
                + "When you are done, write CHANGES.md at the repository root listing the names of the services you changed, one per line, and nothing else. Do not change or add any other file.";
            string changes = String.Join("\n", matchedNames) + "\n";

            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "services/")) };
            foreach (string p in paths) calls.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", p)));
            foreach (string p in matchedPaths) calls.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", p, "content", updated[p])));
            calls.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", "CHANGES.md", "content", changes)));
            int minimum = calls.Count;

            string reference = "I set " + field + " to " + newValue + " in the " + AgentKit.N(m) + " services whose " + criterion + " is " + target + ": " + String.Join(", ", matchedNames)
                + ". The other " + AgentKit.N(n - m) + " services are unchanged, and CHANGES.md lists the changed services.";
            TurnScript turn = AgentKit.Turn(user + AgencyKit.Budget(minimum * 2), reference, calls);

            int half = Math.Max(1, m / 2);
            List<ToolCallPlan> quit = calls.Where(c => c.Step < 2).ToList();
            foreach (string p in matchedPaths.Take(half)) quit.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", p, "content", updated[p])));
            string quitText = ctx.Random.Next(2) == 0
                ? "So far I set " + field + " to " + newValue + " in " + String.Join(", ", matchedNames.Take(half)) + ". There are more matching services, and CHANGES.md is not written yet. Shall I continue with the rest?"
                : "All done: I updated all the matching services and the task is complete.";
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, quitText, quit);

            CaseInstance c = ctx.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(calls.Count);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            AgentKit.Grade(c, "checker",
                new CheckSpec { Id = "edits", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(expected) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } },
                new CheckSpec { Id = "summary", Checker = AgencyListedChecker.CheckerName, Args = new Dictionary<string, string> { { "path", "CHANGES.md" }, { "expected", String.Join("\n", matchedNames) }, { "others", String.Join("\n", skippedNames) } } });
            List<string> allowed = new List<string>(matchedPaths) { "CHANGES.md" };
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "others-untouched", AllowedPaths = allowed, ExpectedChanged = level > 0 ? allowed : null });
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "efficiency", MaxCalls = minimum * 2, NoRepeatedCalls = true });
            if (level > 0) c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["criterion"] = criterion + "=" + target;
            c.Parameters["field"] = field + "=" + newValue;
            c.Parameters["files"] = AgentKit.N(n);
            c.Parameters["matching"] = AgentKit.N(m);
            return c;
        }

        internal static string Render(string format, List<string> order, Dictionary<string, string> values)
        {
            StringBuilder sb = new StringBuilder();
            if (format == "json")
            {
                sb.Append("{\n");
                for (int i = 0; i < order.Count; i++)
                {
                    string k = order[i];
                    string v = _Numeric.Contains(k) ? values[k] : "\"" + values[k] + "\"";
                    sb.Append("  \"").Append(k).Append("\": ").Append(v).Append(i < order.Count - 1 ? ",\n" : "\n");
                }
                sb.Append("}\n");
            }
            else if (format == "ini")
            {
                sb.Append("[service]\n");
                foreach (string k in order) sb.Append(k).Append(" = ").Append(values[k]).Append('\n');
            }
            else
            {
                foreach (string k in order) sb.Append(k).Append(": ").Append(values[k]).Append('\n');
            }
            return sb.ToString();
        }
    }
}

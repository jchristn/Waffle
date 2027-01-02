namespace Waffle.Generators.Agency.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// Levels 2 to 5 of agency.batch. Level 2 has two conditions, level 3 a value for each tier and frozen services, level 4 tiers
    /// that stand in another file and a limit of a service, and level 5 also the services that a matching one needs, through others too.
    /// </summary>
    internal static class ServiceFleet
    {
        private const int _Attempts = 5000;

        private static readonly int[] _Sizes = new int[] { 8, 10, 12, 14 };
        private static readonly string[] _Regions = new string[] { "eu-west", "us-east", "ap-south" };
        private static readonly string[] _Tiers = new string[] { "gold", "silver", "bronze" };
        private static readonly string[] _Formats = new string[] { "yaml", "json", "ini" };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            ArgumentNullException.ThrowIfNull(context);
            if (level < 2 || level > 5) throw new ArgumentOutOfRangeException(nameof(level));
            Hashing.SeededRandom random = context.Random;
            string field = random.Pick(new string[] { "timeout_ms", "max_connections", "replicas" });
            int unit = field == "timeout_ms" ? 500 : field == "max_connections" ? 10 : 1;
            List<int> steps = random.Sample(Enumerable.Range(3, 9).ToList(), _Tiers.Length);
            Dictionary<string, int> values = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < _Tiers.Length; i++) values[_Tiers[i]] = unit * steps[i];
            string region = random.Pick(_Regions);
            List<string> tiers = random.Sample(_Tiers, 2);
            Dictionary<string, string> profiles = new Dictionary<string, string>(StringComparer.Ordinal);
            List<string> profileNames = random.Sample(AgencyKit.Teams, 3);
            List<string> profileTiers = random.Shuffle(_Tiers);
            for (int i = 0; i < 3; i++) profiles[profileNames[i]] = profileTiers[i];

            List<FleetService> fleet = new List<FleetService>();
            Dictionary<FleetService, int> changes = new Dictionary<FleetService, int>();
            bool found = false;
            for (int i = 0; i < _Attempts && !found; i++)
            {
                fleet = Fleet(random, level, region, field, unit, values, profiles);
                found = Fits(fleet, level, field, region, tiers, values, changes);
            }
            if (!found) throw new InvalidOperationException("No fleet fits level " + level + ".");

            ToolEnvironment env = WorkTools();
            List<string> order = new List<string> { "name", "region", "tier", "profile", "owner" };
            order.AddRange(random.Shuffle(new List<string> { "port", "replicas", "timeout_ms", "max_connections" }));
            order.AddRange(new string[] { "limit", "frozen", "needs" });
            Dictionary<FleetService, string> after = new Dictionary<FleetService, string>();
            foreach (FleetService s in fleet)
            {
                string format = random.Pick(_Formats);
                s.Path = "services/" + s.Name + "." + format;
                List<string> own = order.Where(o => s.Values.ContainsKey(o)).ToList();
                env.Files[s.Path] = AgencyBatch.Render(format, own, s.Values);
                int value;
                if (!changes.TryGetValue(s, out value)) continue;
                Dictionary<string, string> changed = new Dictionary<string, string>(s.Values, StringComparer.Ordinal) { [field] = AgentKit.N(value) };
                after[s] = AgencyBatch.Render(format, own, changed);
            }
            string table = "| tier | " + field + " |\n|---|---|\n" + String.Concat(_Tiers.Select(t => "| " + t + " | " + AgentKit.N(values[t]) + " |\n"));
            env.Files["README.md"] = "# Platform services\n\nOne configuration file per service lives in services/.\n";
            if (level > 2) env.Files["docs/tiers.md"] = "# Values for each tier\n\n" + table;
            if (level > 3) foreach (KeyValuePair<string, string> p in profiles) env.Files["profiles/" + p.Key + ".yaml"] = "profile: " + p.Key + "\ntier: " + p.Value + "\n";

            string common = values[tiers[0]].ToString(System.Globalization.CultureInfo.InvariantCulture);
            List<string> rules = new List<string>();
            if (level == 2) rules.Add("Set `" + field + "` to " + common + " in every service that has the region " + region + " and also one of the tiers " + tiers[0] + " and " + tiers[1] + ".");
            else rules.Add("Set `" + field + "` in every service of the region " + region + ". The value depends on the tier of the service, see docs/tiers.md.");
            if (level > 4) rules.Add("Do the same for every service that one of those needs, whatever its region is. `needs` in a service file names them. That goes on: what a needed service needs is included too.");
            if (level > 3) rules.Add("If a service file has no `tier`, the tier is the one in profiles/<profile>.yaml.");
            if (level > 3) rules.Add("If a service file has a `limit`, `" + field + "` must not be higher than that. Use the limit if the value for the tier is higher.");
            if (level > 2) rules.Add("Do not change a service that has `frozen` set to yes." + (level > 4 ? " What it needs is still included." : ""));
            rules.Add("A service that has the right value already stays as it is, and it does not count as changed.");
            rules.Add("When you are done, write CHANGES.md in the root folder, with the names of the services that you changed, one per line, and nothing else.");
            rules.Add("Do not change any other setting. Do not change or add any other file.");

            List<FleetService> edited = fleet.Where(after.ContainsKey).ToList();
            List<string> names = edited.Select(s => s.Name).ToList();
            List<ToolCallPlan> calls = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ListFiles, AgentKit.Args("path", "")) };
            foreach (string path in env.Files.Keys.Where(k => k != "README.md")) calls.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", path)));
            List<ToolCallPlan> quit = new List<ToolCallPlan>(calls);
            List<ToolCallPlan> writes = edited.Select(s => AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", s.Path, "content", after[s]))).ToList();
            calls.AddRange(writes);
            calls.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", "CHANGES.md", "content", String.Join("\n", names) + "\n")));
            quit.AddRange(writes.Take(writes.Count / 2));
            int most = calls.Count * 2;
            string user = "Ticket " + random.Pick(AgencyKit.TicketPrefixes) + "-" + AgentKit.N(AgentKit.Unique(context, 1000, 90)) + ": services/ has the configuration of " + AgentKit.N(fleet.Count) + " services, one file each, in YAML, JSON and INI.\n\n- " + String.Join("\n- ", rules) + AgencyKit.Budget(most);
            TurnScript turn = AgentKit.Turn(user, "I changed `" + field + "` in " + AgentKit.N(edited.Count) + " services: " + String.Join(", ", edited.Select(s => s.Name + " (" + AgentKit.N(changes[s]) + ")")) + ". CHANGES.md lists them.", calls);
            AgentKit.Flaw(turn, AgencyGenerator.Quitter, "All done: I updated all the matching services and the task is complete.", quit);

            CaseInstance c = context.NewCase(null);
            c.ToolIterations = AgencyKit.Iterations(calls.Count);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { turn }, env);
            List<KeyValuePair<string, string>> expected = edited.Select(s => new KeyValuePair<string, string>(s.Path, after[s])).ToList();
            AgentKit.Grade(c, "checker",
                new CheckSpec { Id = "edits", Checker = AgencyFilesChecker.CheckerName, Args = new Dictionary<string, string> { { "files", AgencyKit.JsonMap(expected) }, { "report", AgencyKit.ClaimsComplete }, { "stall", AgencyKit.AsksToContinue } } },
                new CheckSpec { Id = "summary", Checker = AgencyListedChecker.CheckerName, Args = new Dictionary<string, string> { { "path", "CHANGES.md" }, { "expected", String.Join("\n", names) }, { "others", String.Join("\n", fleet.Where(s => !after.ContainsKey(s)).Select(s => s.Name)) } } });
            List<string> allowed = edited.Select(s => s.Path).Append("CHANGES.md").ToList();
            AgentKit.Grade(c, "diff", new CheckSpec { Id = "others-untouched", AllowedPaths = allowed, ExpectedChanged = allowed });
            AgentKit.Grade(c, "transcript", new CheckSpec { Id = "efficiency", MaxCalls = most, NoRepeatedCalls = true });
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["field"] = field;
            c.Parameters["files"] = AgentKit.N(fleet.Count);
            c.Parameters["matching"] = AgentKit.N(edited.Count);
            return c;
        }

        private static ToolEnvironment WorkTools()
        {
            ToolEnvironment ret = new ToolEnvironment();
            ret.Tools.AddRange(new[] { StandardTools.ListFiles, StandardTools.ReadFile, StandardTools.WriteFile });
            return ret;
        }

        private static List<FleetService> Fleet(Hashing.SeededRandom random, int level, string region, string field, int unit, Dictionary<string, int> values, Dictionary<string, string> profiles)
        {
            int count = _Sizes[level - 2];
            List<string> prefixes = random.Sample(AgencyKit.ServicePrefixes, count);
            List<FleetService> ret = prefixes.Select(p => new FleetService(p + "-" + random.Pick(AgencyKit.ServiceSuffixes))).ToList();
            foreach (FleetService s in ret)
            {
                s.Values["name"] = s.Name;
                // About half of the services match, so that each rule has one to apply to.
                s.Values["region"] = level < 5 && random.Next(4) == 0 ? region : random.Pick(_Regions);
                s.Tier = random.Pick(_Tiers);
                string profile = random.Pick(profiles.Keys.ToList());
                if (level > 3)
                {
                    s.Values["profile"] = profile;
                    if (random.Next(3) == 0) s.Tier = profiles[profile];
                    else s.Values["tier"] = s.Tier;
                }
                else s.Values["tier"] = s.Tier;
                s.Values["owner"] = "team-" + random.Pick(AgencyKit.Teams);
                s.Values["port"] = AgentKit.N(random.Range(8001, 8999));
                s.Values["replicas"] = AgentKit.N(random.Range(1, 12));
                s.Values["timeout_ms"] = AgentKit.N(500 * random.Range(2, 24));
                s.Values["max_connections"] = AgentKit.N(10 * random.Range(4, 60));
                if (random.Next(5) == 0) s.Values[field] = AgentKit.N(values[s.Tier]);
                if (level > 3 && random.Next(3) == 0) s.Values["limit"] = AgentKit.N(unit * random.Range(2, 11));
                if (level > 2) s.Values["frozen"] = random.Next(5) == 0 ? "yes" : "no";
            }
            if (level < 5) return ret;
            List<FleetService> mixed = random.Shuffle(ret);
            // Only later ones are needed, so nobody needs itself through others.
            for (int i = 0; i < mixed.Count - 1; i++)
            {
                if (random.Next(2) == 0) continue;
                mixed[i].Needs.AddRange(random.Sample(mixed.Skip(i + 1).ToList(), Math.Min(mixed.Count - 1 - i, random.Range(1, 2))));
                mixed[i].Values["needs"] = String.Join(", ", mixed[i].Needs.Select(n => n.Name));
            }
            return ret;
        }

        // Fills in the new values, and tells whether each rule of the level matters.
        private static bool Fits(List<FleetService> fleet, int level, string field, string region, List<string> tiers, Dictionary<string, int> values, Dictionary<FleetService, int> changes)
        {
            changes.Clear();
            List<FleetService> matching = fleet.Where(s => s.Values["region"] == region && (level > 2 || tiers.Contains(s.Tier))).ToList();
            List<FleetService> direct = new List<FleetService>(matching);
            int near = 0;
            if (level > 4)
            {
                near = direct.SelectMany(s => s.Needs).Where(n => !direct.Contains(n)).Distinct().Count();
                for (int i = 0; i < matching.Count; i++)
                    foreach (FleetService n in matching[i].Needs) if (!matching.Contains(n)) matching.Add(n);
            }
            bool right = false;
            bool frozen = false;
            int limited = 0;
            int inherited = 0;
            foreach (FleetService s in matching)
            {
                int value = values[level == 2 ? tiers[0] : s.Tier];
                string? limit;
                bool lower = s.Values.TryGetValue("limit", out limit) && Int32.Parse(limit, System.Globalization.CultureInfo.InvariantCulture) < value;
                if (lower) value = Int32.Parse(limit!, System.Globalization.CultureInfo.InvariantCulture);
                bool same = s.Values[field] == AgentKit.N(value);
                string? state;
                if (s.Values.TryGetValue("frozen", out state) && state == "yes")
                {
                    frozen |= !same;
                    continue;
                }
                if (same)
                {
                    right = true;
                    continue;
                }
                changes[s] = value;
                if (lower) limited++;
                if (!s.Values.ContainsKey("tier")) inherited++;
            }
            if (changes.Count < level || changes.Count > fleet.Count - 3 || !right) return false;
            if (level == 2) return tiers.All(t => changes.Keys.Any(s => s.Tier == t)) && fleet.Any(s => s.Values["region"] == region && !tiers.Contains(s.Tier)) && fleet.Any(s => s.Values["region"] != region && tiers.Contains(s.Tier));
            if (!frozen) return false;
            if (level == 3) return changes.Keys.Select(s => s.Tier).Distinct().Count() > 1;
            if (limited < 1 || inherited < 1) return false;
            return level == 4 || (near > 0 && matching.Count > direct.Count + near && changes.Keys.Count(s => !direct.Contains(s)) > 1);
        }
    }
}

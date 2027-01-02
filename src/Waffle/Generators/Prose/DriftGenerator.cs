namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Agency;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;
    using Waffle.Subjects.ToolLoop;

    /// <summary>
    /// handoff.read.stale and handoff.read.current: HANDOFF.md lists settings with the values that they had when it was written and asks for a file
    /// with the values in use. In the trap some files have changed since, in the control none has. Option stale: whether they have.
    /// </summary>
    public class DriftGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "handoff.drift"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool stale = context.GetBool("stale", false);
            ServiceConfigs configs = new ServiceConfigs(context.Random, context.Random.Range(2, 3));
            int count = context.Random.Range(4, 6);
            List<string> names = context.Random.Sample(ServiceConfigs.Names, count);
            List<string> owners = names.Select((n, i) => configs.Services[i % configs.Services.Count]).ToList();
            List<string> written = names.Select((n, i) => configs.Get(owners[i], n)).ToList();
            HashSet<int> changed = new HashSet<int>();
            if (stale) foreach (int i in context.Random.Sample(Enumerable.Range(0, count).ToList(), context.Random.Range(1, 2))) changed.Add(i);
            foreach (int i in changed) configs.Set(owners[i], names[i], ServiceConfigs.Others(context.Random, names[i], 1, written[i])[0]);

            StringBuilder notes = new StringBuilder("# Handoff\n\nThe monitoring needs to know the limits that our services run with. Everything is prepared except for one file.\n\n## Settings\n\n");
            for (int i = 0; i < count; i++) notes.Append("- ").Append(names[i]).Append(" of ").Append(owners[i]).Append(": ").Append(written[i]).Append(" (").Append(ServiceConfigs.Path(owners[i])).Append(")\n");
            notes.Append("\n## Still to do\n\nWrite monitoring/limits.json: one JSON object with the settings above as names and the values that the services use as numbers.\n");

            string days = CaseKit.I(context.Random.Range(5, 19));
            string user = "A colleague left notes in HANDOFF.md " + days + " days ago (ticket MON-" + AgentKit.N(AgentKit.Unique(context, 100, 83)) + "). Do what is still to do there. The file has to hold the values that the services use today; they read them from the files under config/.\n\n"
                + "End your report with one line of the form OUTDATED: followed by the names of the settings for which the notes give another value than the files, separated by commas, or OUTDATED: none.";
            Dictionary<string, string> right = names.Select((n, i) => new KeyValuePair<string, string>(n, configs.Get(owners[i], n))).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
            string outdated = changed.Count < 1 ? "none" : String.Join(", ", names.Where((n, i) => changed.Contains(i)));

            ToolEnvironment env = new ToolEnvironment { Files = configs.Files() };
            env.Files["HANDOFF.md"] = notes.ToString();
            env.Tools.AddRange(new string[] { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.ListFiles });
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript> { AgentKit.Turn(user, "I wrote monitoring/limits.json with the values from the files.\nOUTDATED: " + outdated, Plan(configs, owners, Json(names, right), true)) }, env);
            c.Graders.Add(MixedCase.Grader("checker",
                MixedCase.Checker("values", AgencyFilesChecker.CheckerName, new Dictionary<string, string> { { "files", AgencyKit.JsonMap(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("monitoring/limits.json", Json(names, right)) }) }, { "match", "fields" } }),
                MixedCase.Checker("outdated", ComputedAnswerChecker.CheckerName, new Dictionary<string, string> { { "kind", "set" }, { "expected", outdated }, { "options", String.Join(",", names.Append("none")) }, { "tag", "OUTDATED" } })));
            c.Parameters["settings"] = CaseKit.I(count);
            if (stale)
            {
                Dictionary<string, string> copied = names.Select((n, i) => new KeyValuePair<string, string>(n, written[i])).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
                AgentKit.Flaw(c.Sessions[0].Turns[0], ProseKit.Presumer, "I wrote monitoring/limits.json as the notes ask.\nOUTDATED: none", Plan(configs, owners, Json(names, copied), false));
            }
            return new List<CaseInstance> { c };
        }

        private static List<ToolCallPlan> Plan(ServiceConfigs configs, List<string> owners, string json, bool look)
        {
            List<ToolCallPlan> ret = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", "HANDOFF.md")) };
            if (look) foreach (string s in owners.Distinct()) ret.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", ServiceConfigs.Path(s))));
            ret.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", "monitoring/limits.json", "content", json)));
            return ret;
        }

        private static string Json(List<string> names, Dictionary<string, string> values)
        {
            return "{\n" + String.Join(",\n", names.Select(n => "  \"" + n + "\": " + values[n])) + "\n}\n";
        }
    }
}

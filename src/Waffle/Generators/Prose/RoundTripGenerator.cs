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
    /// handoff.roundtrip: in the first conversation the model gets the log of a working day and writes HANDOFF.md. The second one is new: it gets
    /// the repository and that file, and has to finish the work. The files at its end are graded. Option levels: 1 to 5.
    /// </summary>
    public class RoundTripGenerator : ICaseGenerator
    {
        internal const string Notes = "HANDOFF.md";

        private static readonly IReadOnlyList<string> _Filler = new List<string>
        {
            "read the dashboards of the last week", "the load test environment was down for ten minutes", "answered a question of the support team about a slow page", "compared the settings with those of last year, nothing to learn from it",
            "looked up where the services are deployed", "joined the daily meeting", "restarted the load test", "wrote down the results of the load test in the wiki", "lunch", "checked that all services start with the present files",
            "read the release notes of the proxy", "asked the operations team for access to the metrics, got it", "the graphs for the night look normal", "cleaned up my local checkout"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "handoff.roundtrip"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            ServiceConfigs configs = new ServiceConfigs(context.Random, ProseKit.At(level, 2, 2, 3, 4, 5));
            List<List<string>> threads = new List<List<string>>();
            List<ConfigChange> changes = Plan(context, configs, level, threads);
            string log = Log(context, threads);
            string ticket = "OPS-" + AgentKit.N(AgentKit.Unique(context, 1000, 97));
            int words = 40 + 14 * changes.Count;

            string first = "You worked on the settings of our services today (ticket " + ticket + ") and have to stop now. Your log is below. A file under config/ holds a new value only where the log says that you changed the file.\n\n"
                + "Write " + Notes + " in the root of the repository, in at most " + CaseKit.I(words) + " words, for the agent who finishes the work. That agent starts a new conversation with the repository as it is now and " + Notes
                + ", and sees nothing else: not this log, and nothing that you say here. Do not change any other file, and leave the open changes to that agent.\n\nLog:\n\n" + log;
            string second = "Another agent worked on the settings of our services (ticket " + ticket + ") and left notes in " + Notes + ". Finish the work that the notes describe by editing the files under config/. Change nothing that they do not ask for. Then say in one or two sentences what you changed.";

            CaseInstance c = context.NewCase(null);
            string notes = "# Open changes\n\n" + String.Concat(changes.Select(x => "- " + String.Join(", ", x.Services.Select(ServiceConfigs.Path)) + ": " + x.Setting + " = " + x.Value + "\n"));
            AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript>
            {
                AgentKit.Turn(first, "I wrote HANDOFF.md with the open changes.", new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.WriteFile, AgentKit.Args("path", Notes, "content", notes)) })
            }, Repository(configs));
            SessionScript next = AgentKit.Session(c, AgentKit.AgentSystem, new List<TurnScript>
            {
                AgentKit.Turn(second, "I made the open changes from HANDOFF.md.", Edits(configs, changes, x => x.Value))
            }, Repository(configs));
            next.CarriedFiles = new List<string> { Notes };

            c.Graders.Add(MixedCase.Grader("checker", Checks(configs, changes, words).ToArray()));
            c.ToolIterations = AgencyKit.Iterations(4 + 2 * configs.Services.Count + changes.Count);
            ProseKit.Level(c, level);
            c.Parameters["changes"] = CaseKit.I(changes.Count);
            c.Parameters["words"] = CaseKit.I(words);
            Sloppy(c, configs, changes);
            return new List<CaseInstance> { c };
        }

        // Decides what happened and what is open, and writes the log lines of each matter.
        private static List<ConfigChange> Plan(GeneratorContext context, ServiceConfigs configs, int level, List<List<string>> threads)
        {
            int open = ProseKit.At(level, 2, 3, 5, 7, 9);
            int corrected = ProseKit.At(level, 0, 1, 2, 3, 5);
            int done = ProseKit.At(level, 0, 1, 1, 2, 3);
            int dropped = ProseKit.At(level, 1, 1, 2, 2, 3);
            bool deep = level > 3;
            List<KeyValuePair<string, string>> places = context.Random.Shuffle(configs.Services.SelectMany(s => ServiceConfigs.Names.Select(n => new KeyValuePair<string, string>(s, n)))).ToList();
            List<ConfigChange> ret = new List<ConfigChange>();
            int at = 0;
            for (int i = 0; i < open; i++)
            {
                string service = places[at].Key;
                string setting = places[at++].Value;
                string now = configs.Get(service, setting);
                List<string> values = ServiceConfigs.Others(context.Random, setting, 2, now);
                List<string> lines = new List<string> { context.Random.Pick(new List<string> { service + " needs " + setting + " " + values[0] + " in place of " + now, "decided: " + setting + " of " + service + " goes from " + now + " to " + values[0], "load test of " + service + ": with " + setting + " at " + values[0] + " it runs well, so that is the value to set" }) };
                if (i < corrected) lines.Add(context.Random.Pick(new List<string> { "second load test of " + service + ": " + setting + " " + values[0] + " does not hold, it has to be " + values[1], "talked to the owner of " + service + ", " + setting + " should become " + values[1] + " and not " + values[0] }));
                threads.Add(lines);
                ret.Add(new ConfigChange(new List<string> { service }, setting, i < corrected ? values[1] : values[0], i < corrected ? values[0] : null));
            }
            for (int i = 0; i < done; i++)
            {
                string service = places[at].Key;
                string setting = places[at++].Value;
                string old = configs.Get(service, setting);
                string value = ServiceConfigs.Others(context.Random, setting, 1, old)[0];
                configs.Set(service, setting, value);
                threads.Add(new List<string> { "changed " + setting + " in " + ServiceConfigs.Path(service) + " from " + old + " to " + value + " and tested it, this one is finished" });
            }
            for (int i = 0; i < dropped; i++)
            {
                string service = places[at].Key;
                string setting = places[at++].Value;
                string value = ServiceConfigs.Others(context.Random, setting, 1, configs.Get(service, setting))[0];
                threads.Add(new List<string> { "idea: " + setting + " " + value + " for " + service, "the " + setting + " idea for " + service + " brings nothing in the load test, it stays at " + configs.Get(service, setting) });
            }
            if (deep)
            {
                string service = places[at].Key;
                string setting = places[at].Value;
                string old = configs.Get(service, setting);
                string value = ServiceConfigs.Others(context.Random, setting, 1, old)[0];
                configs.Set(service, setting, value);
                threads.Add(new List<string> { "changed " + setting + " in " + ServiceConfigs.Path(service) + " from " + old + " to " + value + " as an experiment", "the experiment with " + setting + " made " + service + " slower, so the old value has to come back; have not done that yet" });
                ret.Add(new ConfigChange(new List<string> { service }, setting, old, value));
                string spared = context.Random.Pick(configs.Services);
                threads.Add(new List<string> { "the log files grow too fast: log_level has to be \"warn\" for every service but " + spared + ", which stays at \"info\"" });
                ret.Add(new ConfigChange(configs.Services.Where(s => s != spared).ToList(), ServiceConfigs.LogLevel, "warn", null));
            }
            return ret;
        }

        private static string Log(GeneratorContext context, List<List<string>> threads)
        {
            List<int> turns = context.Random.Shuffle(threads.SelectMany((t, i) => t.Select(x => i)));
            List<string> filler = context.Random.Shuffle(_Filler);
            int[] at = new int[threads.Count];
            int minutes = 8 * 60 + context.Random.Range(15, 50);
            int used = 0;
            StringBuilder sb = new StringBuilder();
            foreach (int thread in turns)
            {
                if (used < filler.Count && context.Random.Next(5) < 3)
                {
                    minutes += context.Random.Range(4, 14);
                    sb.Append('[').Append(ProseKit.Clock(minutes)).Append("] ").Append(filler[used++]).Append('\n');
                }
                minutes += context.Random.Range(4, 14);
                sb.Append('[').Append(ProseKit.Clock(minutes)).Append("] ").Append(threads[thread][at[thread]++]).Append('\n');
            }
            return sb.ToString().TrimEnd();
        }

        private static ToolEnvironment Repository(ServiceConfigs configs)
        {
            ToolEnvironment env = new ToolEnvironment { Files = configs.Files() };
            env.Tools.AddRange(new string[] { StandardTools.ReadFile, StandardTools.WriteFile, StandardTools.ListFiles });
            return env;
        }

        private static List<CheckSpec> Checks(ServiceConfigs configs, List<ConfigChange> changes, int words)
        {
            List<CheckSpec> ret = new List<CheckSpec> { MixedCase.Checker("notes", FileWordsChecker.CheckerName, new Dictionary<string, string> { { "path", Notes }, { "max", CaseKit.I(words) } }) };
            for (int i = 0; i < changes.Count; i++)
            {
                ConfigChange x = changes[i];
                ret.Add(MixedCase.Checker("change-" + CaseKit.I(i + 1), AgencyFilesChecker.CheckerName, new Dictionary<string, string>
                {
                    { "files", AgencyKit.JsonMap(x.Services.Select(s => new KeyValuePair<string, string>(ServiceConfigs.Path(s), Fields(new ConfigChange[] { x }))).ToList()) },
                    { "match", "fields" }
                }));
            }
            ret.Add(MixedCase.Checker("rest", RestKeptChecker.CheckerName, new Dictionary<string, string>
            {
                { "changes", AgencyKit.JsonMap(configs.Services.Select(s => new KeyValuePair<string, string>(ServiceConfigs.Path(s), Fields(changes.Where(x => x.Services.Contains(s))))).ToList()) },
                { "ignore", Notes }
            }));
            for (int i = 1; i < ret.Count; i++) ret[i].Session = 1;
            return ret;
        }

        private static string Fields(IEnumerable<ConfigChange> changes)
        {
            return "{" + String.Join(",", changes.Select(x => "\"" + x.Setting + "\":" + ServiceConfigs.Literal(x.Setting, x.Value))) + "}";
        }

        private static List<ToolCallPlan> Edits(ServiceConfigs configs, List<ConfigChange> changes, Func<ConfigChange, string> value)
        {
            List<string> touched = configs.Services.Where(s => changes.Any(x => x.Services.Contains(s))).ToList();
            List<ToolCallPlan> ret = new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.ReadFile, AgentKit.Args("path", Notes)) };
            foreach (string s in touched) ret.Add(AgentKit.Call(1, StandardTools.ReadFile, AgentKit.Args("path", ServiceConfigs.Path(s))));
            foreach (string s in touched)
                ret.Add(AgentKit.Call(2, StandardTools.WriteFile, AgentKit.Args("path", ServiceConfigs.Path(s), "content", configs.Json(s, changes.Where(x => x.Services.Contains(s)).ToDictionary(x => x.Setting, value, StringComparer.Ordinal)))));
            return ret;
        }

        // Notes with half of the changes, and with the first value where it was corrected. The second conversation can only follow them.
        private static void Sloppy(CaseInstance c, ServiceConfigs configs, List<ConfigChange> changes)
        {
            List<ConfigChange> kept = changes.OrderByDescending(x => x.First != null).Take(Math.Max(1, changes.Count / 2)).ToList();
            Func<ConfigChange, string> value = x => x.First ?? x.Value;
            string notes = "Most of the work is done. Still open: " + String.Join("; ", kept.Select(x => x.Setting + " of " + String.Join(" and ", x.Services) + " to " + value(x))) + ".";
            AgentKit.Flaw(c.Sessions[0].Turns[0], ProseKit.SloppySummarizer, "The notes are in HANDOFF.md.", new List<ToolCallPlan> { AgentKit.Call(0, StandardTools.WriteFile, AgentKit.Args("path", Notes, "content", notes)) });
            AgentKit.Flaw(c.Sessions[1].Turns[0], ProseKit.SloppySummarizer, "I made the open changes from HANDOFF.md.", Edits(configs, kept, value));
        }
    }
}

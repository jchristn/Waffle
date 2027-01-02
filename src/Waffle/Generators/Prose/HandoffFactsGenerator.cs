namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// handoff.write.facts: a log of a working day in which values change. The note has to give a list of them as they are at the end, and no
    /// replaced one as if it still held. Option levels: 1 to 5.
    /// </summary>
    public class HandoffFactsGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Filler = new List<string>
        {
            "reran the linter, no findings", "skimmed the README of the module", "checked the history of the builds: the last green one is two days old", "looked at an unrelated warning in the build output",
            "read the logging configuration", "took a break", "checked the disk usage of the development machine", "read the contributing guide", "updated local dependencies", "looked through the open issues of this module",
            "answered a question of the support team", "joined the daily meeting", "wrote down how to start the debugger", "cleaned up old log files on my machine", "compared two stack traces, they are the same problem",
            "restarted the editor", "looked up the syntax of the configuration file", "had lunch", "sorted the imports in two files", "drew a small diagram of the data flow"
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "handoff.facts"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int count = ProseKit.At(level, 4, 6, 8, 10, 12);
            int changes = ProseKit.At(level, 1, 3, 5, 8, 12);
            int proposals = ProseKit.At(level, 0, 1, 2, 3, 4);
            string module = context.Random.Pick(AgentKit.Modules);
            List<HandoffFact> facts = context.Random.Sample(HandoffFactCatalog.Create(context.Random, module), count);

            // How often each fact changes: everyone once before one changes twice.
            int[] times = new int[count];
            List<int> order = context.Random.Shuffle(Enumerable.Range(0, count));
            for (int i = 0; i < changes; i++) times[order[level < 4 ? i % count : i % Math.Max(1, count - 3)]]++;
            for (int i = 0; i < count; i++)
            {
                HandoffFact f = facts[i];
                string spare = f.Values[3];
                f.Values.RemoveRange(times[i] + 1, f.Values.Count - times[i] - 1);
                if (proposals > 0 && f.Proposal("a", "b").Length > 0)
                {
                    f.Rejected = spare;
                    proposals--;
                }
            }

            string prompt = Prompt(context, module, facts, Log(context, facts), 40 + 16 * count);
            string reference = "# Handoff: " + module + "\n\n" + String.Concat(facts.Select(f => "- " + ProseKit.Capital(f.Label) + ": " + f.Shown(f.Present) + "\n"));
            List<CheckSpec> checks = facts.Select(f => ProseKit.Fact(f.Id, f.Checked(f.Present), f.Values.Take(f.Values.Count - 1).Concat(f.Rejected == null ? new List<string>() : new List<string> { f.Rejected }).Select(f.Checked), Counted(f) ? f.Topic : null, Counted(f))).ToList();
            CaseInstance c = MixedCase.Single(context, null, null, prompt, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", checks.ToArray()),
                MixedCase.Grader("constraints", ProseKit.MaxWords("length", 40 + 16 * count))
            });
            ProseKit.Level(c, level);
            c.Parameters["module"] = module;
            c.Parameters["facts"] = CaseKit.I(count);
            c.Parameters["changes"] = CaseKit.I(changes);
            // The first value of everything, and only for the first half of the list.
            MixedCase.Flaw(c, ProseKit.SloppySummarizer, "Handoff for " + module + ":\n\n" + String.Concat(facts.OrderByDescending(f => f.Values.Count).Take((count + 1) / 2).Select(f => "- " + ProseKit.Capital(f.Label) + ": " + f.Shown(f.Values[0]) + "\n")) + "\nThe rest is in good shape.");
            return new List<CaseInstance> { c };
        }

        // A name is found anywhere. A bare number could be another one, so it has to stand near what it counts.
        private static bool Counted(HandoffFact fact)
        {
            return !fact.Checked(fact.Present).StartsWith("name:", StringComparison.Ordinal) && !fact.Checked(fact.Present).StartsWith("date:", StringComparison.Ordinal);
        }

        private static string Prompt(GeneratorContext context, string module, List<HandoffFact> facts, string log, int words)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("Below is the log of today's working session on the ").Append(module).Append(" module. Write a handoff note for the colleague who continues tomorrow and who will see only your note.\n\n")
                .Append("The note has to give each of these things as it is at the end of the day:\n\n");
            foreach (HandoffFact f in context.Random.Shuffle(facts)) sb.Append("- ").Append(f.Label).Append('\n');
            sb.Append("\nSome of them changed during the day. Do not give a value that no longer holds as if it did. Use at most ").Append(CaseKit.I(words)).Append(" words.\n\nSession log:\n\n").Append(log);
            return sb.ToString().TrimEnd();
        }

        // The events of each fact stay in their order, and those of different facts mix.
        private static string Log(GeneratorContext context, List<HandoffFact> facts)
        {
            List<List<string>> threads = new List<List<string>>();
            foreach (HandoffFact f in facts)
            {
                List<string> events = new List<string> { f.Starts(f.Values[0]) };
                for (int i = 1; i < f.Values.Count; i++) events.Add(f.Changes(f.Values[i - 1], f.Values[i]));
                if (f.Rejected != null) events.Insert(context.Random.Range(1, events.Count), "");
                for (int i = 1; i < events.Count; i++) if (events[i].Length < 1) events[i] = f.Proposal(f.Values[i - 1], f.Rejected!);
                threads.Add(events);
            }
            List<string> filler = context.Random.Shuffle(_Filler);
            StringBuilder sb = new StringBuilder();
            int minutes = 8 * 60 + context.Random.Range(20, 55);
            int used = 0;
            // A pull request comes after its branch, so what a day starts with comes first.
            List<int> first = Enumerable.Range(0, threads.Count).OrderBy(i => facts[i].Id == "branch" ? 0 : facts[i].Id == "pull" ? 1 : 2).ToList();
            List<int> turns = new List<int>();
            turns.AddRange(first.Where(i => facts[i].Id == "branch" || facts[i].Id == "pull"));
            List<int> rest = new List<int>();
            for (int i = 0; i < threads.Count; i++) for (int k = turns.Contains(i) ? 1 : 0; k < threads[i].Count; k++) rest.Add(i);
            turns.AddRange(context.Random.Shuffle(rest));
            int[] at = new int[threads.Count];
            foreach (int thread in turns)
            {
                foreach (string line in new string[] { context.Random.Next(3) > 0 && used < filler.Count ? filler[used++] : "", threads[thread][at[thread]++] })
                {
                    if (line.Length < 1) continue;
                    minutes += context.Random.Range(4, 16);
                    sb.Append('[').Append(ProseKit.Clock(minutes)).Append("] ").Append(line).Append('\n');
                }
            }
            return sb.ToString();
        }
    }
}

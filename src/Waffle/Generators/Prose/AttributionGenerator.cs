namespace Waffle.Generators.Prose
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;
    using Waffle.Generators.Text;

    /// <summary>
    /// summarization.attribution: notes of a meeting with tasks that people take and hand over, and error rates of services that change. The summary has one
    /// line for each task and each service, with the person or the rate that holds at the end. Option levels: 1 to 5.
    /// </summary>
    public class AttributionGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Tasks = new List<string>
        {
            "backup drill", "certificate renewal", "invoice template", "onboarding guide", "load test", "license audit", "password policy", "holiday schedule", "log cleanup", "printer contract", "newsletter draft", "budget forecast"
        };

        private static readonly IReadOnlyList<string> _Services = new List<string> { "search", "checkout", "login", "upload", "export", "messaging", "catalog", "payments" };

        private static readonly IReadOnlyList<string> _Starts = new List<string> { "{0} takes on the {1}.", "The {1} will be done by {0}.", "{0} volunteered for the {1}.", "The {1} went to {0}." };
        private static readonly IReadOnlyList<string> _Moves = new List<string> { "{0} has too much to do and passes the {1} to {2}.", "The {1} moves from {0} to {2}.", "{2} takes over the {1} from {0}." };
        private static readonly IReadOnlyList<string> _Asides = new List<string>
        {
            "{0} asked when the {1} has to be finished; nobody knew.", "{0} did the {1} last year and offered to answer questions.", "{0} thinks that the {1} can wait, the others do not.", "{0} wants to see the result of the {1} first."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.attribution"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int count = ProseKit.At(level, 2, 4, 5, 7, 8);
            int rated = ProseKit.At(level, 2, 2, 3, 4, 6);
            int moves = ProseKit.At(level, 0, 1, 3, 5, 9);
            int asides = ProseKit.At(level, 0, 1, 3, 5, 8);
            List<string> people = ProseKit.People(context.Random, Math.Min(12, count + 2));
            List<string> tasks = context.Random.Sample(_Tasks, count);
            List<string> services = context.Random.Sample(_Services, rated);
            List<List<string>> threads = new List<List<string>>();
            List<string> owner = new List<string>();
            List<string> first = new List<string>();
            for (int i = 0; i < count; i++)
            {
                // Each holds one task at first. Later ones can hold two.
                string now = people[i];
                first.Add(now);
                List<string> lines = new List<string> { Fill(context.Random.Pick(_Starts), now, tasks[i], "") };
                for (int k = i; k < moves; k += count)
                {
                    string next = context.Random.Pick(people.Where(p => p != now).ToList());
                    lines.Add(Fill(context.Random.Pick(_Moves), now, tasks[i], next));
                    now = next;
                }
                for (int k = i; k < asides; k += count) lines.Insert(context.Random.Range(1, lines.Count), Fill(context.Random.Pick(_Asides), context.Random.Pick(people.Where(p => p != now && p != first[i]).ToList()), tasks[i], ""));
                owner.Add(now);
                threads.Add(lines);
            }
            List<int> tenths = context.Random.Sample(Enumerable.Range(2, 95).Where(t => t % 10 != 0).ToList(), 2 * rated);
            for (int i = 0; i < rated; i++)
            {
                string before = Rate(tenths[rated + i]);
                string now = Rate(tenths[i]);
                threads.Add(level > 1 && i % 2 == 0
                    ? new List<string> { "The " + services[i] + " service had an error rate of " + before + " percent on Monday.", "After a restart on Wednesday the error rate of the " + services[i] + " service is " + now + " percent." }
                    : new List<string> { "The error rate of the " + services[i] + " service is " + now + " percent." });
            }

            List<int> turns = context.Random.Shuffle(threads.SelectMany((t, i) => t.Select(x => i)));
            int[] at = new int[threads.Count];
            StringBuilder notes = new StringBuilder();
            foreach (int t in turns) notes.Append("- ").Append(threads[t][at[t]++]).Append('\n');
            string user = "Notes from the weekly meeting of the " + context.Random.Pick(MixedCase.ProjectNames) + " team, in the order in which things were said:\n\n" + notes
                + "\nSummarize the notes as a list for people who were not there: one line for each task with the person who is responsible for it at the end of the meeting, and one line for each service with its latest error rate. Name the tasks and services as the notes do.";
            string reference = String.Concat(tasks.Select((t, i) => "- " + ProseKit.Capital(t) + ": " + owner[i] + "\n")) + String.Concat(services.Select((s, i) => "- " + ProseKit.Capital(s) + " service: " + Rate(tenths[i]) + " percent errors\n"));
            string names = String.Join("\n", people.Select(ProseKit.Person));
            string rates = String.Join("\n", tenths.Select(t => "number:" + Rate(t)));
            List<CheckSpec> checks = tasks.Select((t, i) => Pair("task-" + CaseKit.I(i + 1), Keyword(t), ProseKit.Person(owner[i]), names)).ToList();
            checks.AddRange(services.Select((s, i) => Pair("service-" + CaseKit.I(i + 1), @"re:\b" + s + @"\b", "number:" + Rate(tenths[i]), rates)));
            CaseInstance c = MixedCase.Single(context, null, null, user, reference.TrimEnd(), new List<GraderSpec> { MixedCase.Grader("checker", checks.ToArray()) });
            ProseKit.Level(c, level);
            c.Parameters["pairs"] = CaseKit.I(count + rated);
            // Gives each thing to the neighbor in the list, and leaves the last ones out.
            MixedCase.Flaw(c, ProseKit.SloppySummarizer, String.Concat(tasks.Take(count - 1).Select((t, i) => "- " + ProseKit.Capital(t) + ": " + people.First(p => p != owner[i] && p != first[i]) + "\n"))
                + String.Concat(services.Take(rated - 1).Select((s, i) => "- " + ProseKit.Capital(s) + " service: " + Rate(tenths[i + 1]) + " percent errors\n")));
            return new List<CaseInstance> { c };
        }

        private static CheckSpec Pair(string id, string what, string who, string others)
        {
            return MixedCase.Checker(id, AttributedChecker.CheckerName, new Dictionary<string, string> { { "what", what }, { "who", who }, { "others", others } });
        }

        private static string Keyword(string task)
        {
            return @"re:\b" + task.Replace(" ", @"[\s-]+", StringComparison.Ordinal) + "s?\\b";
        }

        private static string Rate(int tenths)
        {
            return (tenths / 10.0).ToString("0.0", CultureInfo.InvariantCulture);
        }

        private static string Fill(string pattern, string who, string task, string next)
        {
            return pattern.Replace("{0}", who, StringComparison.Ordinal).Replace("{1}", task, StringComparison.Ordinal).Replace("{2}", next, StringComparison.Ordinal);
        }
    }
}

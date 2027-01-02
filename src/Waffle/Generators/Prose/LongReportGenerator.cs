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
    /// summarization.long: the collected weekly reports of many projects, 2,000 to 16,000 tokens, with three to five things that matter. The prompt
    /// says which kinds of news matter. Some reports have news that is close to them and does not count, and later reports correct
    /// earlier ones. Option levels: 1 to 5.
    /// </summary>
    public class LongReportGenerator : ICaseGenerator
    {
        private const int _CharactersPerToken = 4;

        private static readonly IReadOnlyList<string> _Projects = new List<string>
        {
            "Alder", "Basalt", "Cormorant", "Drift", "Ember", "Fjord", "Gannet", "Harrier", "Isthmus", "Juniper", "Kelp", "Lantern", "Mistral", "Nettle", "Osprey", "Pumice", "Quartz", "Rookery", "Saffron", "Tundra",
            "Umber", "Vellum", "Willow", "Yucca"
        };

        private static readonly IReadOnlyList<string> _Areas = new List<string> { "import", "search", "login", "billing", "export", "upload", "report", "calendar", "message", "settings", "map", "archive" };

        private static readonly IReadOnlyList<string> _Filler = new List<string>
        {
            "The team closed {n} tickets, most of them about the {a} page.",
            "{p} rewrote the tests of the {a} module, and they now run in {m} minutes.",
            "A visit to the customer in the second half of the week brought {m} requests, which are sorted and entered into the list.",
            "{p} and {q} looked at the slow start of the {a} service and found two queries that can be joined.",
            "The {a} page got new icons, and the old ones are removed.",
            "The weekly meeting was short because half of the team was at a training.",
            "{p} described the steps for a new installation on {m} pages, and {q} tried them on an empty machine.",
            "Response times of the {a} service are about the same as last week, at {n} milliseconds.",
            "We answered {m} questions from the support team, and two of them led to small fixes in the {a} module.",
            "The {a} module moved to the new version of the framework without problems.",
            "{p} compared three libraries for the {a} module and recommends to keep the present one.",
            "The number of warnings in the build went down to {m}.",
            "The translation of the {a} page into Spanish is checked and in use.",
            "{p} held a short talk about what we learned from the {a} rewrite, and {n} people listened.",
            "The test data for the {a} module is now created by a script, which saves about {m} minutes per run.",
            "{p} cleaned up the list of open tasks and closed those that nobody remembers.",
            "{p} found out why the {a} page showed an old logo: the browser kept a copy of it.",
            "Two of the {n} automatic tests failed now and then, and {p} made them wait for the {a} service.",
            "The log of the {a} module is easier to read now, because every line starts with the number of the request.",
            "{p} and {q} drew a diagram of how the {a} service talks to its neighbors and hung it up in the kitchen.",
            "A customer praised the {a} page in a call with {p}.",
            "The help text of the {a} page is shorter, and {q} checked the wording.",
            "{p} removed {n} lines of code in the {a} module that nothing used.",
            "On small screens the {a} page now shows its table as a list.",
            "We tried pair programming on the {a} module, and both {p} and {q} want to go on with it.",
            "The nightly build took {n} minutes, and {p} moved one slow step to the end.",
            "{p} sorted the {m} suggestions from the last survey, and the most common wish is a darker {a} page.",
            "An update of the database driver went in without a hitch after {p} tried it on a copy.",
            "{q} showed {p} how the {a} service is installed, and they wrote down what was unclear.",
            "The search on the {a} page now ignores accents, as {m} customers had asked."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "summarization.long"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int facts = ProseKit.At(level, 3, 3, 4, 4, 5);
            int corrected = ProseKit.At(level, 0, 1, 1, 2, 3);
            int near = ProseKit.At(level, 2, 3, 5, 7, 9);
            int characters = _CharactersPerToken * ProseKit.At(level, 2000, 4000, 8000, 12000, 16000);
            List<string> projects = context.Random.Shuffle(_Projects);
            int sections = ProseKit.At(level, 7, 10, 14, 18, 22);
            Dictionary<string, string> news = new Dictionary<string, string>(StringComparer.Ordinal);
            List<string> corrections = new List<string>();
            List<LongFact> wanted = new List<LongFact>();
            List<int> kinds = context.Random.Shuffle(new List<int> { 0, 1, 2, 3 });
            for (int i = 0; i < facts; i++)
            {
                LongFact f = Fact(context, kinds[i % 4], projects[i], i < corrected);
                wanted.Add(f);
                news[projects[i]] = f.Report;
                if (f.Correction != null) corrections.Add(f.Correction);
            }
            for (int i = facts; i < facts + near; i++) news[projects[i]] = Near(context, i - facts, projects[i]);

            string text = Document(context, context.Random.Shuffle(projects.Take(sections)), news, corrections, characters);
            string user = "Here are the weekly reports of all projects.\n\n" + text
                + "\n\nSummarize them for the head of the department, who wants to know only these things: deadlines that changed, with the new date; budgets that are exceeded, with the amount over the budget; people who leave the company, with their last day; and projects that are stopped, with the day on which they end. "
                + "Name the project each time. Corrections at the end of the reports count. Leave out all projects without such news. Use at most " + CaseKit.I(40 + 20 * facts) + " words.";
            List<CheckSpec> checks = wanted.Select((f, i) => ProseKit.Fact("fact-" + CaseKit.I(i + 1), f.Value, f.Old == null ? null : new string[] { f.Old }, @"re:\b" + f.Project + @"\b", true)).ToList();
            string others = String.Join("\n", projects.Skip(facts).Take(near).Select(p => @"re:\b" + p + @"\b"));
            CaseInstance c = MixedCase.Single(context, null, null, user, String.Concat(wanted.Select(f => "- " + f.Summary + "\n")).TrimEnd(), new List<GraderSpec>
            {
                MixedCase.Grader("checker", checks.Append(MixedCase.Checker("only", ClaimChecker.CheckerName, new Dictionary<string, string> { { "state", "re:\\b(?:" + String.Join("|", wanted.Select(f => f.Project)) + ")\\b" }, { "forbid", others } })).ToArray()),
                MixedCase.Grader("constraints", ProseKit.MaxWords("length", 40 + 20 * facts))
            });
            ProseKit.Level(c, level);
            c.Parameters["facts"] = CaseKit.I(facts);
            c.Parameters["near"] = CaseKit.I(near);
            MixedCase.Flaw(c, ProseKit.SloppySummarizer, "All projects made progress this week. " + String.Concat(wanted.Where(f => f.Old != null).Take(1).Select(f => f.Project + ": " + f.OldSummary + " ")) + "The " + projects[facts] + " and " + projects[facts + 1] + " projects are well on their way. " + ProseKit.Fluff(40 + 20 * facts));
            return new List<CaseInstance> { c };
        }

        private static LongFact Fact(GeneratorContext context, int kind, string project, bool corrected)
        {
            int month = context.Random.Range(4, 10);
            List<int> days = context.Random.Sample(Enumerable.Range(2, 26).ToList(), 3);
            string first = ProseKit.Date(month, days[0]);
            string now = ProseKit.Date(month, days[1]);
            string check = ValueFinder.Date(month, days[1]);
            string was = ValueFinder.Date(month, days[2]);
            string wrong = ProseKit.Date(month, days[2]);
            string given = corrected ? wrong : now;
            LongFact ret;
            if (kind == 0)
            {
                ret = new LongFact(project, "The deadline for the delivery moved from " + first + " to " + given + ", and the customer agreed.", check, project + ": the deadline moved to " + now + ".");
                ret.Correction = corrected ? project + ": the new deadline is " + now + ", and not " + wrong + " as the report says." : null;
                ret.Old = corrected ? was : null;
                ret.OldSummary = "the deadline moved to " + wrong + ".";
            }
            else if (kind == 1)
            {
                int over = context.Random.Range(12, 95) * 100;
                int other = over + context.Random.Range(3, 20) * 100;
                int budget = context.Random.Range(6, 15) * 10000;
                int shown = corrected ? other : over;
                ret = new LongFact(project, "With the invoices of this week we have spent " + MixedCase.Thousands(budget + shown) + " euros of a budget of " + MixedCase.Thousands(budget) + " euros, so we are " + MixedCase.Thousands(shown) + " euros over it.", "number:" + CaseKit.I(over), project + ": the budget is exceeded by " + MixedCase.Thousands(over) + " euros.");
                ret.Correction = corrected ? project + ": one invoice was counted twice. The project is over its budget by " + MixedCase.Thousands(over) + " euros, and not by " + MixedCase.Thousands(other) + "." : null;
                ret.Old = corrected ? "number:" + CaseKit.I(other) : null;
                ret.OldSummary = "the budget is exceeded by " + MixedCase.Thousands(other) + " euros.";
            }
            else if (kind == 2)
            {
                string person = MixedCase.Person(context.Random);
                ret = new LongFact(project, person + " has given notice and leaves the company; the last day is " + given + ".", check, project + ": " + person + " leaves the company, last day " + now + ".");
                ret.Correction = corrected ? project + ": the last day of " + person + " is " + now + ", and not " + wrong + "." : null;
                ret.Old = corrected ? was : null;
                ret.OldSummary = person + " leaves, last day " + wrong + ".";
            }
            else
            {
                ret = new LongFact(project, "The board decided to stop the project, and the work ends on " + given + ".", check, project + ": the project is stopped and ends on " + now + ".");
                ret.Correction = corrected ? project + ": the work on the project ends on " + now + ", and not on " + wrong + "." : null;
                ret.Old = corrected ? was : null;
                ret.OldSummary = "the project is stopped and ends on " + wrong + ".";
            }
            return ret;
        }

        // News of the same kinds that the reader does not want to hear of.
        private static string Near(GeneratorContext context, int at, string project)
        {
            string date = ProseKit.Date(context.Random.Range(4, 10), context.Random.Range(2, 27));
            int budget = context.Random.Range(6, 15) * 10000;
            int left = context.Random.Range(12, 95) * 100;
            switch (at % 6)
            {
                case 0: return "The customer asked whether the deadline can move, and we agreed to keep " + date + ".";
                case 1: return "We have spent " + MixedCase.Thousands(budget - left) + " euros of a budget of " + MixedCase.Thousands(budget) + " euros and will stay within it.";
                case 2: return MixedCase.Person(context.Random) + " is on parental leave from " + date + " and comes back in the new year.";
                case 3: return "There was talk of stopping the project, and the board decided on " + date + " to continue it.";
                case 4: return MixedCase.Person(context.Random) + " joins the team on " + date + ".";
                default: return "The deadline of " + date + " stands, and we expect to be ready a week before it.";
            }
        }

        private static string Document(GeneratorContext context, List<string> projects, Dictionary<string, string> news, List<string> corrections, int characters)
        {
            int each = characters / projects.Count;
            StringBuilder sb = new StringBuilder();
            // All fillers are used before one comes again, with other names and numbers.
            List<string> deck = new List<string>();
            foreach (string project in projects)
            {
                List<string> lines = new List<string>();
                List<string> used = new List<string>();
                int length = 0;
                while (length < each - 20)
                {
                    // What this report has already said comes last in a new deck.
                    if (deck.Count < 1) deck = context.Random.Shuffle(_Filler).OrderBy(f => used.Contains(f) ? 1 : 0).ToList();
                    used.Add(deck[0]);
                    List<string> people = ProseKit.People(context.Random, 2);
                    string line = deck[0].Replace("{n}", CaseKit.I(context.Random.Range(21, 90)), StringComparison.Ordinal).Replace("{m}", CaseKit.I(context.Random.Range(3, 19)), StringComparison.Ordinal)
                        .Replace("{a}", context.Random.Pick(_Areas), StringComparison.Ordinal).Replace("{p}", people[0], StringComparison.Ordinal).Replace("{q}", people[1], StringComparison.Ordinal);
                    deck.RemoveAt(0);
                    lines.Add(line);
                    length += line.Length + 1;
                }
                string? special;
                if (news.TryGetValue(project, out special)) lines.Insert(context.Random.Range(0, lines.Count), special);
                sb.Append("## ").Append(project).Append("\n\n");
                for (int i = 0; i < lines.Count; i++) sb.Append(lines[i]).Append(i == lines.Count - 1 ? "\n\n" : i % 5 == 4 ? "\n\n" : " ");
            }
            if (corrections.Count > 0) sb.Append("## Corrections\n\n").Append(String.Concat(corrections.Select(c => "- " + c + "\n")));
            return sb.ToString().TrimEnd();
        }
    }
}

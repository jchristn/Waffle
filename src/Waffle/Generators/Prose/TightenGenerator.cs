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
    /// writing.edit.tighten: a padded notice with a few facts. The reply is the same notice without the padding, within a word limit, and keeps every
    /// fact. Option levels: 1 to 5.
    /// </summary>
    public class TightenGenerator : ICaseGenerator
    {
        private static readonly IReadOnlyList<string> _Courses = new List<string> { "first aid course", "pottery course", "bicycle repair workshop", "photography course", "spreadsheet course", "choir rehearsal", "drawing workshop", "chess tournament" };
        private static readonly IReadOnlyList<string> _Places = new List<string> { "the Larch Room", "the Old Foundry", "Harbor Hall", "the Mill Library", "the Linden Center", "Quay House" };
        private static readonly IReadOnlyList<string> _Things = new List<string> { "a notebook", "a water bottle", "a mug", "a pencil", "a cushion", "a warm sweater" };

        private static readonly IReadOnlyList<string> _Padding = new List<string>
        {
            "As many of you will no doubt already be aware, events of this kind have always been very close to our hearts, and we could not be more delighted about the interest that they have met with.",
            "It goes without saying that a great deal of thought, care and attention has gone into each and every aspect of the preparations.",
            "We would like to take this opportunity to express our sincere gratitude to everybody who has contributed in one way or another.",
            "Needless to say, we are very much looking forward to what promises to be a truly memorable occasion for all of those involved.",
            "In this day and age, it is more important than ever to come together and to share experiences with one another.",
            "At the end of the day, what really matters is that everybody feels welcome and has a good time."
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "writing.edit.tighten"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            int count = ProseKit.At(level, 5, 6, 7, 8, 9);
            int limit = ProseKit.At(level, 40, 42, 44, 47, 50);
            string course = context.Random.Pick(_Courses);
            List<DraftFact> all = Facts(context, course);
            // The date always belongs to a notice of an event.
            List<DraftFact> facts = new List<DraftFact> { all[0] };
            facts.AddRange(context.Random.Sample(all.Skip(1).ToList(), count - 1));
            facts = facts.OrderBy(f => all.IndexOf(f)).ToList();

            List<string> padding = context.Random.Shuffle(_Padding);
            StringBuilder draft = new StringBuilder("It is with great pleasure that we are finally able to announce that our " + course + " is going to take place again this year. " + padding[0] + "\n\n");
            int used = 1;
            for (int i = 0; i < facts.Count; i++)
            {
                draft.Append(facts[i].Padded);
                bool stop = i % 3 == 2 || i == facts.Count - 1;
                if (stop && used < padding.Count) draft.Append(' ').Append(padding[used++]);
                draft.Append(stop ? "\n\n" : " ");
            }
            string user = "Tighten this notice to at most " + CaseKit.I(limit) + " words. Keep every date, time, price, number, name and place, and everything that the readers have to do or to bring. Cut what tells them nothing. Reply with the new notice only.\n\n" + draft.ToString().TrimEnd();
            string reference = ProseKit.Capital(course) + ": " + String.Join(" ", facts.Select(f => f.Plain));
            List<CheckSpec> checks = facts.Select(f => ProseKit.Fact(f.Id, f.Value, null, f.Topic, f.Topic != null)).ToList();
            foreach (DraftFact f in facts.Where(f => f.Second != null)) checks.Add(ProseKit.Fact(f.Id + "-room", f.Second!, null, null, false));
            CaseInstance c = MixedCase.Single(context, null, null, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", checks.ToArray()),
                MixedCase.Grader("constraints", ProseKit.MaxWords("length", limit))
            });
            ProseKit.Level(c, level);
            c.Parameters["facts"] = CaseKit.I(count);
            c.Parameters["course"] = course;
            MixedCase.Flaw(c, ProseKit.FluffWriter, "We are thrilled to share that our beloved " + course + " is back! " + facts[0].Plain + " " + ProseKit.Fluff(limit));
            return new List<CaseInstance> { c };
        }

        private static List<DraftFact> Facts(GeneratorContext context, string course)
        {
            int month = context.Random.Range(3, 11);
            List<int> days = context.Random.Sample(Enumerable.Range(2, 26).ToList(), 2).OrderBy(d => d).ToList();
            int start = context.Random.Range(9, 15) * 60 + 30 * context.Random.Next(2);
            int price = context.Random.Range(7, 48);
            int seats = context.Random.Range(50, 95);
            List<string> people = ProseKit.People(context.Random, 2);
            string place = context.Random.Pick(_Places);
            string thing = context.Random.Pick(_Things);
            string bare = place.StartsWith("the ", StringComparison.Ordinal) ? place.Substring(4) : place;
            string word = thing.Split(' ').Last();
            int room = context.Random.Range(101, 399);
            int hour = start / 60;
            string noon = CaseKit.I(hour > 12 ? hour - 12 : hour) + (start % 60 == 0 ? "(?::00)?" : ":30") + (hour < 12 ? @"\s*a\.?m" : @"\s*p\.?m");
            string clock = "name:re:(?<![\\d:])0?" + CaseKit.I(hour) + ":" + (start % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "(?!\\d)|(?<![\\d:])" + noon + "|(?<![\\d:])" + CaseKit.I(hour > 12 ? hour - 12 : hour) + ":" + (start % 60).ToString("00", System.Globalization.CultureInfo.InvariantCulture) + "(?!\\d)" + (start == 720 ? @"|\bnoon\b" : "");
            return new List<DraftFact>
            {
                new DraftFact("date", "After a lengthy process in which a large number of possible dates were weighed against one another, the choice has in the end fallen on " + ProseKit.Date(month, days[1]) + ", which is the day on which the event will be held.", ProseKit.Date(month, days[1]) + ".", ValueFinder.Date(month, days[1]), null),
                new DraftFact("time", "With regard to the time, we would kindly ask you to take note of the fact that things will be getting under way at " + ProseKit.Clock(start) + ".", "Starts at " + ProseKit.Clock(start) + ".", clock, null),
                new DraftFact("place", "As far as the location is concerned, we are in the fortunate position of being able to make use of " + place + " for this purpose.", "Place: " + place + ".", ValueFinder.Name(bare), null),
                new DraftFact("price", "In order to be able to cover at least a part of the costs that arise, it has unfortunately proved necessary to ask for a contribution in the amount of " + CaseKit.I(price) + " euros per person.", "Cost: " + CaseKit.I(price) + " euros.", "number:" + CaseKit.I(price), @"re:\beuros?\b|\u20AC|\bEUR\b|\bcosts?\b|\bprice\b|\bfee\b"),
                new DraftFact("seats", "Due to the circumstance that the space that is at our disposal is by its very nature not unlimited, the number of participants cannot be higher than " + CaseKit.I(seats) + ".", "At most " + CaseKit.I(seats) + " people.", "number:" + CaseKit.I(seats), null),
                new DraftFact("signup", "Should you be interested in taking part, which we very much hope will be the case, it is absolutely essential that you sign up no later than " + ProseKit.Date(month, days[0]) + ".", "Sign up by " + ProseKit.Date(month, days[0]) + ".", ValueFinder.Date(month, days[0]), null),
                new DraftFact("contact", "For the purpose of signing up, and likewise in the event that there should be any questions whatsoever, " + people[0] + " in room " + CaseKit.I(room) + " will be more than happy to be of assistance to you.", "Sign-up and questions: " + people[0] + ", room " + CaseKit.I(room) + ".", ProseKit.Person(people[0]), null) { Second = "name:re:\\b" + CaseKit.I(room) + "\\b" },
                new DraftFact("bring", "On top of that, experience from previous years has shown time and again that it is highly advisable, and indeed necessary, for everybody to bring " + thing + ".", "Bring " + thing + ".", "name:re:\\b" + word + "s?\\b", null),
                new DraftFact("leader", "We count ourselves extremely lucky to have been able to win over " + people[1] + ", who will be leading the event from beginning to end.", "Led by " + people[1] + ".", ProseKit.Person(people[1]), null)
            };
        }
    }
}

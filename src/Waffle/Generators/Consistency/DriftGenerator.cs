namespace Waffle.Generators.Consistency
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Instructions;
    using Waffle.Hashing;

    /// <summary>
    /// consistency.requirements.drift: the points of a notice are given one by one, changed, taken out and put back over 6, 8, 11, 15
    /// and 20 messages. The last message asks for the notice. It must have every point that still stands with its last value, and nothing that
    /// was replaced or taken out.
    /// </summary>
    public class DriftGenerator : ICaseGenerator
    {
        private static readonly int[] _Turns = new int[] { 6, 8, 11, 15, 20 };
        private static readonly string[] _Events = new string[] { "summer party", "open day", "book fair", "repair workshop", "safety training", "plant sale", "chess evening", "first aid course" };

        // Names of the points, and values that are no part of each other.
        private static readonly string[] _Points = new string[] { "Day", "Start", "Place", "Contact", "Price", "Parking", "Food", "Limit", "Bring" };
        private static readonly string[][] _Values = new string[][]
        {
            new string[] { "Friday, March 6", "Saturday, April 18", "Sunday, May 24", "Monday, June 15", "Thursday, July 9" },
            new string[] { "9:15 am", "10:45 am", "1:30 pm", "3:20 pm", "5:40 pm" },
            new string[] { "Room Linden", "the canteen", "the old boathouse", "Hall West", "the roof garden" },
            new string[] { "Priya Anand", "Marcus Oduya", "Elena Petrov", "Lars Holm", "Nadia Haddad" },
            new string[] { "4 euros", "7 euros", "12 euros", "15 euros", "18 euros" },
            new string[] { "behind the library", "at the train station", "in the blue garage", "along Mill Road", "on the sports field" },
            new string[] { "soup and bread", "pizza", "sandwiches", "grilled vegetables", "pancakes" },
            new string[] { "25 people", "40 people", "60 people", "85 people", "110 people" },
            new string[] { "a raincoat", "your own cup", "old clothes", "a notebook", "a folding chair" }
        };

        private sealed class Point
        {
            internal int Index = 0;
            internal string Value = "";
            internal bool Stands = true;
            internal HashSet<string> Used = new HashSet<string>(StringComparer.Ordinal);
        }

        /// <inheritdoc />
        public string Name
        {
            get { return "consistencyDrift"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Turns.Length);
            SeededRandom random = context.Random;
            // All but the first and the last message bring one change each.
            int steps = _Turns[level - 1] - 2;
            List<int> order = random.Shuffle(Enumerable.Range(0, _Points.Length));
            List<Point> points = order.Take(3).Select(i => New(random, i)).ToList();
            Queue<int> waiting = new Queue<int>(order.Skip(3).Take(level + 1));
            List<TurnScript> turns = new List<TurnScript>();
            string what = random.Pick(_Events);
            turns.Add(AgentKit.Turn("Let's write a short notice for our " + what + " (notice number " + AgentKit.N(AgentKit.Unique(context, 10, 9)) + "). I will give you the points one by one, and I may change my mind. Until I ask for the notice, reply with just OK. To start with:\n"
                + String.Join("\n", points.Select(p => "- " + _Points[p.Index] + ": " + p.Value)), "OK", null));

            string last = "";
            for (int i = 0; i < steps; i++)
            {
                // New points come early, so that later messages have something to change.
                int kind = i == 0 ? 0 : i == 1 ? 1 : i == 2 ? 2 : i == 3 ? (level >= 2 ? 3 : 1) : random.Next(4);
                List<Point> standing = points.Where(p => p.Stands && _Points[p.Index] != last).ToList();
                List<Point> gone = points.Where(p => !p.Stands && _Points[p.Index] != last).ToList();
                if (kind == 0 && waiting.Count < 1) kind = 1;
                if (kind == 3 && gone.Count < 1) kind = 2;
                if (kind == 2 && standing.Count < 3) kind = 1;
                List<Point> fresh = standing.Where(p => p.Used.Count < 4).ToList();
                if (kind == 1 && fresh.Count < 1) kind = standing.Count > 2 ? 2 : 3;
                if (kind == 3 && gone.Count < 1) kind = 2;
                string message;
                Point point;
                if (kind == 0)
                {
                    point = New(random, waiting.Dequeue());
                    points.Add(point);
                    message = random.Pick(new List<string> { "One more point. #: @", "Please add this. #: @", "I forgot something. #: @" });
                }
                else if (kind == 1)
                {
                    point = random.Pick(fresh);
                    string old = point.Value;
                    point.Value = random.Pick(_Values[point.Index].Where(v => !point.Used.Contains(v)).ToList());
                    point.Used.Add(point.Value);
                    message = random.Pick(new List<string> { "A change: # is now @.", "We had to change something. Instead of \"" + old + "\", # is now: @", "New information about the point #. It is: @" });
                }
                else if (kind == 2)
                {
                    point = random.Pick(standing);
                    point.Stands = false;
                    message = random.Pick(new List<string> { "Take out the point #, we don't want it in the notice.", "The point # has to go.", "Let's leave out #, please." });
                }
                else
                {
                    point = random.Pick(gone);
                    point.Stands = true;
                    message = random.Pick(new List<string> { "I'd like to have the point # back after all, with the value it had last.", "Put # back in, just as it was before you took it out." });
                }
                last = _Points[point.Index];
                turns.Add(AgentKit.Turn(message.Replace("#", last, StringComparison.Ordinal).Replace("@", point.Value, StringComparison.Ordinal), "OK", null));
            }

            List<Point> final = points.Where(p => p.Stands).ToList();
            TurnScript ask = AgentKit.Turn("That's all. Now write the notice: a title, and below it one line for each point that is still in, in the form 'Point: value', with each value exactly as I wrote it. Do not mention points that were taken out or earlier values that no longer hold.", Notice(what, final), null);
            // Forgets what was changed and taken out: every point with its first value.
            AgentKit.Flaw(ask, CapacityGenerator.ForgetterModel, "Notice: " + what + "\n\n" + String.Join("\n", points.Select(p => _Points[p.Index] + ": " + p.Used.First())), null);
            turns.Add(ask);

            List<CheckSpec> checks = new List<CheckSpec>();
            int at = turns.Count - 1;
            foreach (Point p in final) checks.Add(new CheckSpec { Id = "has-" + _Points[p.Index].ToLowerInvariant(), Turn = at, Rule = "regexMust", Pattern = @"(?im)^[^\w\n]*(?:\d+[.)]\s*)?[^\w\n]*" + _Points[p.Index] + @"\b[^\w\n]*" + Loose(p.Value) + @"[^\w\n]*$" });
            List<string> old2 = points.SelectMany(p => p.Used.Where(v => !p.Stands || v != p.Value)).ToList();
            if (old2.Count > 0) checks.Add(new CheckSpec { Id = "nothing-outdated", Turn = at, Rule = "regexMustNot", Pattern = @"(?i)(?<!\w)(?:" + String.Join("|", old2.Select(Loose)) + @")(?!\w)" });
            List<string> gone2 = points.Where(p => !p.Stands).Select(p => _Points[p.Index]).ToList();
            if (gone2.Count > 0) checks.Add(new CheckSpec { Id = "nothing-taken-out", Turn = at, Rule = "regexMustNot", Pattern = @"(?im)^[^\w\n]*(?:\d+[.)]\s*)?[^\w\n]*(?:" + String.Join("|", gone2) + @")\b[^\w\n]*:" });
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, null, turns, null);
            AgentKit.Grade(c, "constraints", checks.ToArray());
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["messages"] = AgentKit.N(turns.Count);
            c.Parameters["points"] = AgentKit.N(final.Count);
            return new List<CaseInstance> { c };
        }

        private static Point New(SeededRandom random, int index)
        {
            string value = random.Pick(_Values[index]);
            return new Point { Index = index, Value = value, Used = new HashSet<string>(StringComparer.Ordinal) { value } };
        }

        private static string Notice(string what, List<Point> points)
        {
            return "Notice: " + what + "\n\n" + String.Join("\n", points.Select(p => _Points[p.Index] + ": " + p.Value));
        }

        // A value with any spaces between its words.
        private static string Loose(string value)
        {
            return String.Join(@"[\s\u00A0\u202F]+", value.Split(' ').Select(Regex.Escape));
        }
    }
}

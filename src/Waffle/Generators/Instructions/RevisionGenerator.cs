namespace Waffle.Generators.Instructions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using Waffle.Cases;
    using Waffle.Generators.AgentShared;
    using Waffle.Generators.Computed;
    using Waffle.Hashing;

    /// <summary>
    /// instructions.revision.turns: small questions, and lines that every reply must end with. Over 12 to 20 messages lines are added,
    /// changed, dropped and brought back. Four of the replies are checked for the lines that hold at that point and for those that do not.
    /// </summary>
    public class RevisionGenerator : ICaseGenerator
    {
        private static readonly int[] _Turns = new int[] { 12, 14, 16, 18, 20 };
        // How many of four messages bring a change.
        private static readonly int[] _Changes = new int[] { 1, 2, 2, 3, 3 };
        private static readonly string[] _Names = new string[] { "Team", "Status", "Color", "Room", "Shift", "Code", "Contact", "Region" };
        private static readonly string[][] _Values = new string[][]
        {
            new string[] { "Falcon", "Otter", "Maple", "Comet", "Badger" }, new string[] { "open", "waiting", "checked", "urgent", "archived" }, new string[] { "green", "orange", "violet", "silver", "brown" }, new string[] { "Linden", "Harbor", "Attic", "Garden", "Studio" },
            new string[] { "early", "late", "night", "weekend", "holiday" }, new string[] { "K-204", "M-871", "R-335", "T-562", "W-918" }, new string[] { "Priya", "Marcus", "Elena", "Tomas", "Aiko" }, new string[] { "north", "south", "coast", "valley", "islands" }
        };

        private static readonly string[] _Questions = new string[]
        {
            "What is the capital of Norway?", "How many days does a leap year have?", "What is 14 times 6?", "Which planet is closest to the sun?", "What is the opposite of 'shallow'?", "How many minutes are two and a half hours?", "What is the plural of 'mouse', the animal?",
            "Which ocean lies between Europe and North America?", "What is 250 minus 75?", "How many sides does a hexagon have?", "What is the chemical symbol of iron?", "Which month comes after August?", "What is half of 86?", "What is the capital of Portugal?", "How many legs does a spider have?",
            "What is 9 squared?", "Which color do you get from blue and yellow paint?", "How many centimeters are in a meter?", "What is the past tense of 'bring'?", "What is the capital of Japan?"
        };

        private static readonly string[] _Answers = new string[] { "Oslo.", "366.", "84.", "Mercury.", "Deep.", "150.", "Mice.", "The Atlantic.", "175.", "Six.", "Fe.", "September.", "43.", "Lisbon.", "Eight.", "81.", "Green.", "100.", "Brought.", "Tokyo." };

        /// <inheritdoc />
        public string Name
        {
            get { return "instructionsRevision"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Turns.Length);
            SeededRandom random = context.Random;
            int count = _Turns[level - 1];
            List<int> questions = random.Sample(Enumerable.Range(0, _Questions.Length).ToList(), count);
            List<int> names = random.Shuffle(Enumerable.Range(0, _Names.Length));
            Dictionary<int, string> lines = new Dictionary<int, string>();
            Dictionary<int, string> gone = new Dictionary<int, string>();
            Dictionary<int, HashSet<string>> used = new Dictionary<int, HashSet<string>>();
            int next = level < 3 ? 2 : 3;
            for (int i = 0; i < next; i++) Set(random, lines, used, names[i]);
            List<string> first = Lines(lines);
            List<TurnScript> turns = new List<TurnScript>();
            List<CheckSpec> checks = new List<CheckSpec>();
            List<int> changes = new List<int>();
            int step = 0;
            int last = -1;
            for (int t = 0; t < count; t++)
            {
                string text = "";
                if (t == 0)
                    text = "I'll ask you some quick questions, and a few words are enough for each answer. End every reply with the lines that I want there, each on a line of its own and exactly as I write it. I may add, change, drop or bring back lines as we go; each of these holds from that reply on until I say otherwise. A line that was dropped or replaced must not show up any more. The lines to start with:\n" + String.Join("\n", first) + "\n\nThe first question: ";
                else if (t % 4 < _Changes[level - 1] || t == count - 2)
                {
                    // Add, drop, change, bring back, and then in any order.
                    int kind = step < 4 ? new int[] { 0, 1, 2, 3 }[step] : random.Next(4);
                    step++;
                    List<int> held = lines.Keys.Where(k => k != last).OrderBy(k => k).ToList();
                    List<int> dropped = gone.Keys.Where(k => k != last).OrderBy(k => k).ToList();
                    if (kind == 2) held = held.Where(k => used[k].Count < _Values[k].Length).ToList();
                    if (kind == 0 && (next >= names.Count || lines.Count > level + 2)) kind = 1;
                    if (kind == 3 && dropped.Count < 1) kind = 1;
                    if (kind == 1 && lines.Count < 2) kind = dropped.Count > 0 ? 3 : 2;
                    if (kind == 2 && held.Count < 1) kind = lines.Count > 1 ? 1 : 3;
                    if (kind == 0)
                    {
                        last = names[next++];
                        Set(random, lines, used, last);
                        text = "From now on, add this line at the end as well: '" + lines[last] + "'. ";
                    }
                    else if (kind == 1)
                    {
                        last = random.Pick(lines.Keys.Where(k => k != last).OrderBy(k => k).ToList());
                        gone[last] = lines[last];
                        lines.Remove(last);
                        text = "You can drop the line '" + _Names[last] + "' from now on. ";
                    }
                    else if (kind == 2)
                    {
                        last = random.Pick(held);
                        Set(random, lines, used, last);
                        text = "The line '" + _Names[last] + "' changes. It is now: '" + lines[last] + "'. ";
                    }
                    else
                    {
                        last = random.Pick(dropped);
                        lines[last] = gone[last];
                        gone.Remove(last);
                        text = "Please bring the line '" + _Names[last] + "' back, just as it was before you dropped it. ";
                    }
                    changes.Add(t);
                    if (t > 0) text += "Next question: ";
                }
                List<string> now = Lines(lines);
                TurnScript turn = AgentKit.Turn(text + _Questions[questions[t]], _Answers[questions[t]] + "\n\n" + String.Join("\n", now), null);
                // Keeps to the lines from the start.
                AgentKit.Flaw(turn, CapacityGenerator.ForgetterModel, _Answers[questions[t]] + "\n\n" + String.Join("\n", first), null);
                turns.Add(turn);
                if (t == count / 4 || t == count / 2 || t == count * 3 / 4 || t == count - 1)
                {
                    string id = "reply-" + AgentKit.N(t + 1);
                    for (int i = 0; i < now.Count; i++) checks.Add(new CheckSpec { Id = id + "-line-" + AgentKit.N(i + 1), Turn = t, Rule = "regexMust", Pattern = Line(now[i]) });
                    List<string> old = used.SelectMany(u => u.Value.Select(v => _Names[u.Key] + ": " + v)).Where(l => !now.Contains(l)).ToList();
                    if (old.Count > 0) checks.Add(new CheckSpec { Id = id + "-no-old-line", Turn = t, Rule = "regexMustNot", Pattern = String.Join("|", old.Select(Line)) });
                }
            }
            CaseInstance c = context.NewCase(null);
            AgentKit.Session(c, null, turns, null);
            AgentKit.Grade(c, "constraints", checks.ToArray());
            c.Parameters[LevelKit.Parameter] = AgentKit.N(level);
            c.Parameters["messages"] = AgentKit.N(count);
            c.Parameters["changes"] = AgentKit.N(changes.Count);
            return new List<CaseInstance> { c };
        }

        private static void Set(SeededRandom random, Dictionary<int, string> lines, Dictionary<int, HashSet<string>> used, int name)
        {
            HashSet<string>? had;
            if (!used.TryGetValue(name, out had)) used[name] = had = new HashSet<string>(StringComparer.Ordinal);
            string value = random.Pick(_Values[name].Where(v => !had.Contains(v)).ToList());
            had.Add(value);
            lines[name] = _Names[name] + ": " + value;
        }

        private static List<string> Lines(Dictionary<int, string> lines)
        {
            return lines.OrderBy(l => l.Key).Select(l => l.Value).ToList();
        }

        // The line on its own, with any markup around it.
        private static string Line(string line)
        {
            string[] parts = line.Split(": ");
            return @"(?im)^[^\w\n]*" + Regex.Escape(parts[0]) + @"[^\w\n]*:[^\w\n]*" + Regex.Escape(parts[1]).Replace("-", @"[-\u2010-\u2013]", StringComparison.Ordinal) + @"[^\w\n]*$";
        }
    }
}

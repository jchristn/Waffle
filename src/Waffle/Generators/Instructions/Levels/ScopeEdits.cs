namespace Waffle.Generators.Instructions.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Output;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of instructions.scope.edit: several edits of a longer document, some for every sentence of a kind with an
    /// exception. All of them refer to the document as it is, so their order does not matter.
    /// </summary>
    internal static class ScopeEdits
    {
        private const int _PerParagraph = 3;
        private static readonly int[] _Paragraphs = new int[] { 5, 6, 8, 10 };
        private static readonly string[] _Days = new string[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday" };
        private static readonly string[] _Numbers = new string[] { "first", "second", "third" };

        /// <summary>
        /// The case of a level.
        /// </summary>
        /// <param name="context">Context.</param>
        /// <param name="level">Level, 2 to 5.</param>
        /// <returns>Case.</returns>
        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            ArgumentNullException.ThrowIfNull(context);
            int size = Math.Clamp(level, 2, 5);
            int count = _Paragraphs[size - 2] * _PerParagraph;
            SeededRandom random = context.Random;
            List<string> names = random.Sample(WordBank.Places, 7).Select(n => Char.ToUpperInvariant(n[0]) + n.Substring(1)).ToList();
            string renamed = names[6];
            while (true)
            {
                // A sentence is a quoted saying (team -1) or a team with a day and a room.
                List<int> teams = Enumerable.Range(0, count).Select(i => random.Next(5) == 0 ? -1 : random.Next(6)).ToList();
                List<int> days = Enumerable.Range(0, count).Select(i => random.Next(_Days.Length)).ToList();
                List<int> rooms = Enumerable.Range(0, count).Select(i => random.Range(11, 14)).ToList();
                List<int> sayings = random.Sample(Enumerable.Range(0, SentenceBank.Sentences.Count).ToList(), SentenceBank.Sentences.Count);
                if (teams.Count(t => t < 0) < 2 || teams.Count(t => t < 0) > 7) continue;
                List<string> sentences = new List<string>();
                int used = 0;
                for (int i = 0; i < count; i++) sentences.Add(teams[i] < 0 ? SentenceBank.Sentences[sayings[used++]] : Meeting(names[teams[i]], _Days[days[i]], rooms[i]));
                if (sentences.Distinct(StringComparer.Ordinal).Count() < count) continue;

                List<string> after = new List<string>(sentences);
                List<string> careless = new List<string>(sentences);
                List<string> edits = new List<string>();

                int quote = random.Pick(Enumerable.Range(0, count).Where(i => teams[i] < 0).ToList());
                string saying = SentenceBank.Sentences[sayings[used]];
                edits.Add("Replace the sentence \"" + sentences[quote] + "\" with \"" + saying + "\"");

                int moved = random.Next(3);
                int room = random.Range(21, 29);
                edits.Add("In every sentence about the " + names[moved] + " team, change the room to room " + room + ".");

                int day = random.Next(_Days.Length);
                int to = (day + random.Range(1, 4)) % _Days.Length;
                int stays = 3;
                if (size >= 3) edits.Add("Move every meeting that is on " + _Days[day] + " to " + _Days[to] + ", except the meetings of the " + names[stays] + " team.");

                int old = random.Pick(new List<int> { moved, 4 });
                int keeps = random.Next(count / _PerParagraph);
                if (size >= 4) edits.Add("The " + names[old] + " team is now called the " + renamed + " team. Use the new name in every paragraph except paragraph " + (keeps + 1) + ".");

                List<int> gone = random.Sample(Enumerable.Range(0, count).Where(i => i != quote).ToList(), size >= 5 ? 2 : 1).OrderBy(i => i).ToList();
                if (gone.Select(i => i / _PerParagraph).Distinct().Count() < gone.Count) continue;
                foreach (int i in gone) edits.Add("Delete the " + _Numbers[i % _PerParagraph] + " sentence of paragraph " + (i / _PerParagraph + 1) + ".");

                List<int> swap = random.Sample(Enumerable.Range(0, count / _PerParagraph).ToList(), 2).OrderBy(i => i).ToList();
                if (size >= 5) edits.Add("Swap paragraphs " + (swap[0] + 1) + " and " + (swap[1] + 1) + ".");

                bool roomUsed = false;
                bool dayUsed = false;
                bool dayKept = false;
                bool nameUsed = false;
                bool nameKept = false;
                for (int i = 0; i < count; i++)
                {
                    if (teams[i] < 0) continue;
                    bool toRoom = teams[i] == moved;
                    bool onDay = size >= 3 && days[i] == day;
                    bool isOld = size >= 4 && teams[i] == old;
                    bool kept = i / _PerParagraph == keeps;
                    if (!gone.Contains(i))
                    {
                        roomUsed |= toRoom;
                        dayUsed |= onDay && teams[i] != stays;
                        dayKept |= onDay && teams[i] == stays;
                        nameUsed |= isOld && !kept;
                        nameKept |= isOld && kept;
                    }
                    after[i] = Meeting(isOld && !kept ? renamed : names[teams[i]], _Days[onDay && teams[i] != stays ? to : days[i]], toRoom ? room : rooms[i]);
                    careless[i] = Meeting(isOld ? renamed : names[teams[i]], _Days[onDay ? to : days[i]], toRoom ? room : rooms[i]);
                }
                if (!roomUsed || (size >= 3 && (!dayUsed || !dayKept)) || (size >= 4 && (!nameUsed || !nameKept))) continue;
                after[quote] = saying;
                // Without an exception to forget, the Forgetter leaves the quoted sentence as it was.
                if (size >= 3) careless[quote] = saying;

                List<string> shuffled = random.Shuffle(edits);
                StringBuilder prompt = new StringBuilder();
                prompt.Append("Make these edits to the document below:\n\n");
                for (int i = 0; i < shuffled.Count; i++) prompt.Append(i + 1).Append(". ").Append(shuffled[i]).Append('\n');
                prompt.Append("\nEvery edit refers to the document as it is below, before any other edit: its paragraph numbers, names, days and sentences. Paragraphs are counted from 1. Where several edits apply to one sentence, make all of them. "
                    + "Change nothing else, not even spacing or punctuation, and keep one empty line between paragraphs. Reply with the full edited document only.\n\n");
                List<int> order = Enumerable.Range(0, count / _PerParagraph).ToList();
                string original = Render(sentences, order, new List<int>());
                prompt.Append(original);
                if (size >= 5)
                {
                    order[swap[0]] = swap[1];
                    order[swap[1]] = swap[0];
                }
                string expected = Render(after, order, gone);
                CaseInstance c = CaseKit.Single(context, null, null, prompt.ToString(), expected);
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["edits"] = CaseKit.I(edits.Count);
                CaseKit.Grader(c, "diff", new CheckSpec { Id = "only-target-changed", ExpectedText = expected, Original = original });
                CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, Render(careless, order, gone));
                return c;
            }
        }

        private static string Meeting(string team, string day, int room)
        {
            return "The " + team + " team meets on " + day + " in room " + room + ".";
        }

        private static string Render(List<string> sentences, List<int> order, List<int> gone)
        {
            return String.Join("\n\n", order.Select(p => String.Join(" ", Enumerable.Range(p * _PerParagraph, _PerParagraph).Where(i => !gone.Contains(i)).Select(i => sentences[i]))));
        }
    }
}

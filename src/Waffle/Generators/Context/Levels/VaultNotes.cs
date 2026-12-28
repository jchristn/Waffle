namespace Waffle.Generators.Context.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Context.Records;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of context.distractor: the codes of several vaults change on many days, some changes were never made, and some
    /// take over the code of another vault. The question asks for the code on one day.
    /// </summary>
    internal static class VaultNotes
    {
        // Vaults, changes of each vault, changes that were never made, and codes taken over from another vault.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 2, 3, 0, 0 }, new int[] { 3, 4, 1, 0 }, new int[] { 3, 5, 2, 1 }, new int[] { 4, 6, 3, 2 } };

        internal static CaseInstance Case(GeneratorContext context, int level, int tokens)
        {
            SeededRandom random = context.Random;
            int[] size = _Sizes[level - 2];
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                List<string> places = ContextKit.Places(random, size[0]);
                int year = random.Range(2025, 2032);
                // Every change has a day of its own. The question is about a day without a change.
                List<int> days = random.Sample(Enumerable.Range(1, 340).ToList(), size[0] * size[1] + 1).ToList();
                int asked = days[^1];
                days.RemoveAt(days.Count - 1);
                days.Sort();
                List<int> vaults = random.Shuffle(Enumerable.Range(0, days.Count).Select(i => i % size[0]));
                HashSet<int> never = random.Sample(Enumerable.Range(size[0], days.Count - size[0]).ToList(), size[2] * 2).ToHashSet();
                Dictionary<int, string> codes = new Dictionary<int, string>();
                List<string> sentences = new List<string>();
                List<string> before = new List<string>();
                string answer = "";
                string last = "";
                HashSet<int> used = new HashSet<int>();
                // The changes that the code of each vault goes back to.
                Dictionary<int, HashSet<int>> made = Enumerable.Range(0, size[0]).ToDictionary(v => v, v => new HashSet<int>());
                // Codes are taken over late, when the vaults have a history. The last one goes to the vault of the question.
                List<int> taken = random.Sample(Enumerable.Range(days.Count / 2, days.Count - days.Count / 2).Where(i => !never.Contains(i)).ToList(), size[3]).OrderBy(i => i).ToList();
                bool ok = true;
                for (int i = 0; i < days.Count; i++)
                {
                    if (days[i] > asked && answer.Length == 0)
                    {
                        codes.TryGetValue(0, out string? now);
                        answer = now ?? "none";
                        used = made[0];
                    }
                    int v = vaults[i];
                    string vault = "the " + places[v] + " vault";
                    if (taken.Contains(i))
                    {
                        bool final = i == taken[^1];
                        int other = final && taken.Count > 1 ? vaults[taken[0]] : random.Pick(Enumerable.Range(0, size[0]).Where(x => x != v).ToList());
                        ok = v == 0 == final && other != v && codes.ContainsKey(other);
                        if (!ok) break;
                        codes[v] = codes[other];
                        made[v] = new HashSet<int>(made[other]) { i };
                        sentences.Add("On " + Day(year, days[i]) + " " + vault + " got the code that the " + places[other] + " vault had on that day.");
                        continue;
                    }
                    string code = ContextKit.Code(random);
                    sentences.Add("On " + Day(year, days[i]) + " the access code for " + vault + " was changed to " + code + ".");
                    last = v == 0 ? code : last;
                    if (never.Contains(i))
                    {
                        sentences.Add("The change of the code for " + vault + " on " + Day(year, days[i]) + " was only planned; it was never made.");
                        continue;
                    }
                    codes[v] = code;
                    made[v] = new HashSet<int> { i };
                }
                // The answer is not the last code of the vault in the notes, and needs the codes that were taken over.
                if (!ok || answer.Length == 0 || answer == "none" || !used.IsSupersetOf(taken) || last == answer) continue;
                List<string> told = random.Shuffle(sentences);
                List<int> offsets;
                string notes = RecordNotes.Write(random, tokens, told, out offsets);
                string prompt = ContextKit.Preamble + notes + "\n\nThe notes are in no particular order. A vault keeps a code from the day on which it gets it until the day on which it gets another one.\n\nQuestion: which access code did the " + places[0] + " vault have on " + Day(year, asked) + "? Work it out, then reply on a final line in the form ANSWER: <code>.";
                CaseInstance c = CaseKit.Single(context, null, null, prompt, "ANSWER: " + answer);
                CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("current", null, answer));
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["entries"] = CaseKit.I(sentences.Count);
                c.Hints["needleOffset"] = CaseKit.I(ContextKit.Preamble.Length + offsets.Where((o, i) => told[i].Contains(answer, StringComparison.Ordinal)).Max());
                CaseKit.Flaw(CaseKit.Turn(c), ContextKit.ShortsightedModel, "ANSWER: " + last);
                return c;
            }
            throw new InvalidOperationException("context.distractor: no suitable history found.");
        }

        private static string Day(int year, int day)
        {
            return new DateOnly(year, 1, 1).AddDays(day - 1).ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
        }
    }
}

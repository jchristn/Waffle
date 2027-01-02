namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// Levels 2 to 5 of reasoning.counterfactual.
    /// </summary>
    internal static class RaceTask
    {
        internal const int Highest = 5;
        private static readonly int[] _Runners = new int[] { 4, 5, 6, 7, 8 };
        private static readonly int[] _Changes = new int[] { 1, 1, 2, 2, 3 };
        private static readonly int[] _Places = new int[] { 1, 1, 1, 2, 3 };
        private static readonly string[] _Ordinals = new string[] { "first", "second", "third" };

        internal static CaseInstance Make(GeneratorContext context, int level)
        {
            ArgumentNullException.ThrowIfNull(context);
            Guard.Range(level, 2, Highest, nameof(level));
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                CaseInstance? c = Try(context, level);
                if (c != null) return c;
            }
            throw new InvalidOperationException("reasoning.counterfactual: no race found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int n = _Runners[level - 1];
            List<string> people = random.Sample(WordBank.Names, n);
            List<RaceStatement> facts = new List<RaceStatement> { new RaceStatement { Runner = 0, Minutes = random.Range(35, 60) } };
            for (int i = 1; i < n; i++)
            {
                RaceStatement s = new RaceStatement { Runner = i, From = random.Next(i), Minutes = random.Range(1, 9) * (random.Next(2) == 0 ? 1 : -1), Wording = random.Next(3) };
                // One runner in the middle of two others, from level 3 on.
                if (level >= 3 && i == n - 2) s.And = random.Pick(Enumerable.Range(0, i).Where(k => k != s.From).ToList());
                facts.Add(s);
            }
            List<int> changed = random.Sample(Enumerable.Range(0, n).Where(i => facts[i].And < 0).ToList(), _Changes[level - 1]);
            List<RaceStatement> after = facts.Select(f => f.Copy()).ToList();
            int place = _Places[level - 1];
            int[]? before = Times(facts);
            if (before == null) return null;
            List<int> places = new List<int> { At(before, place) };
            foreach (int i in changed)
            {
                RaceStatement s = after[i];
                if (s.From < 0) s.Minutes += random.Pick(new List<int> { -8, -6, 6, 8 });
                else if (random.Next(2) == 0) s.Minutes = -s.Minutes;
                else s.Minutes = (s.Minutes < 0 ? -1 : 1) * (Math.Abs(s.Minutes) + random.Range(3, 8));
                int[]? t = Times(after);
                if (t == null) return null;
                places.Add(At(t, place));
            }
            // The last change decides, and the answer is a new one.
            int right = places[^1];
            if (right == places[0] || (places.Count > 2 && right == places[^2])) return null;

            List<int> order = level >= 3 ? random.Shuffle(Enumerable.Range(0, n)) : Enumerable.Range(0, n).ToList();
            string ordinal = _Ordinals[place - 1];
            string prompt = CaseKit.I(n) + " friends ran a race, all of them at the same time. " + String.Join(" ", order.Select(i => facts[i].Text(people)))
                + "\n\nQuestion 1: Who finished " + ordinal + "?\nQuestion 2: Suppose that " + (changed.Count == 1 ? "one statement was different" : CaseKit.I(changed.Count) + " of the statements were different") + ":\n"
                + String.Join("\n", changed.Select(i => "- Instead of \"" + facts[i].Text(people) + "\" it is: \"" + after[i].Text(people) + "\""))
                + "\nEvery other statement stays true as it is written, so other times may change too. Who would have finished " + ordinal + " then?\n\nWork it out. Then give the two names on final lines in the form ORIGINAL: <name> and CHANGED: <name>.";
            int[] first = before;
            int[] second = Times(after) ?? first;
            string reference = "Times as stated: " + String.Join(", ", people.Select((p, i) => p + " " + CaseKit.I(first[i]))) + ".\nWith the changes: " + String.Join(", ", people.Select((p, i) => p + " " + CaseKit.I(second[i]))) + ".\nORIGINAL: " + people[places[0]] + "\nCHANGED: " + people[right];
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ORIGINAL: " + people[places[0]] + "\nCHANGED: " + people[places[0]]);
            string options = String.Join(",", people.OrderBy(p => p, StringComparer.Ordinal));
            CheckSpec original = LevelKit.Answer("original", "choice", people[places[0]], options);
            original.Args!["tag"] = "ORIGINAL";
            CheckSpec change = LevelKit.Answer("changed", "choice", people[right], options);
            change.Args!["tag"] = "CHANGED";
            CaseKit.Grader(c, "checker", original, change);
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["runners"] = CaseKit.I(n);
            c.Parameters["changes"] = CaseKit.I(changed.Count);
            return c;
        }

        // The times in minutes, or null when two are the same, one is out of reach, or a middle is not a whole number.
        private static int[]? Times(List<RaceStatement> facts)
        {
            int[] t = new int[facts.Count];
            for (int i = 0; i < facts.Count; i++)
            {
                RaceStatement s = facts[i];
                if (s.And >= 0)
                {
                    if ((t[s.From] + t[s.And]) % 2 != 0) return null;
                    t[i] = (t[s.From] + t[s.And]) / 2;
                }
                else t[i] = s.Minutes + (s.From < 0 ? 0 : t[s.From]);
                if (t[i] < 12) return null;
            }
            return t.Distinct().Count() == t.Length ? t : null;
        }

        private static int At(int[] times, int place)
        {
            return Enumerable.Range(0, times.Length).OrderBy(i => times[i]).ElementAt(place - 1);
        }
    }
}

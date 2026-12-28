namespace Waffle.Generators.Reasoning.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of reasoning.deduction.grid: more people, more categories, and clues that join two statements.
    /// </summary>
    internal static class GridPuzzles
    {
        // People, and what they have besides a name.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 5, 2 }, new int[] { 5, 3 }, new int[] { 6, 3 }, new int[] { 6, 4 } };
        private static readonly string[] _Pets = new string[] { "cat", "dog", "parrot", "rabbit", "turtle", "hamster", "goldfish", "canary" };
        private static readonly string[] _Colors = new string[] { "red", "blue", "green", "yellow", "white", "brown", "gray", "orange" };
        private static readonly string[] _Jobs = new string[] { "baker", "pilot", "nurse", "teacher", "tailor", "gardener", "plumber", "singer" };
        private static readonly string[] _Drinks = new string[] { "tea", "coffee", "milk", "juice", "water", "cocoa", "lemonade", "cider" };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int n = _Sizes[level - 2][0];
            int kinds = _Sizes[level - 2][1];
            string[][] names = new string[][] { random.Sample(WordBank.Names, n).ToArray(), random.Sample(_Pets, n).ToArray(), random.Sample(_Colors, n).ToArray(), random.Sample(_Jobs, n).ToArray(), random.Sample(_Drinks, n).ToArray() };
            // owner[i] is the person who has item i.
            int[] owner = Enumerable.Range(0, n).Concat(Enumerable.Range(0, kinds).SelectMany(k => random.Shuffle(Enumerable.Range(0, n)))).ToArray();
            List<GridRule> pool = new List<GridRule>();
            for (int a = 0; a < owner.Length; a++)
            {
                for (int b = (a / n + 1) * n; b < owner.Length; b++)
                {
                    bool same = owner[a] == owner[b];
                    // A clue that gives an item to a named person takes away much of the work.
                    if (same && (a < n ? random.Next(8) > 0 : random.Next(3) > 0)) continue;
                    pool.Add(new GridRule(new GridAtom(a, b, same)));
                }
            }
            int joined = level < 3 ? 0 : pool.Count / 3;
            for (int i = 0; i < joined; i++)
            {
                GridAtom x = Atom(random, owner, n);
                GridAtom y = Atom(random, owner, n);
                bool first = Holds(owner, x);
                bool second = Holds(owner, y);
                if (x.First == y.First && x.Second == y.Second) continue;
                bool either = random.Next(2) == 0;
                if (either ? first != second : !first || second) pool.Add(new GridRule(x, y, either));
            }
            pool = random.Shuffle(pool);
            int count = n * kinds;
            while (GridSolver.Count(n, kinds + 1, pool.GetRange(0, count), 2) > 1) count = Math.Min(pool.Count, count + 4);
            List<GridRule> clues = pool.GetRange(0, count);
            for (int i = clues.Count - 1; i >= 0; i--)
            {
                GridRule removed = clues[i];
                clues.RemoveAt(i);
                if (GridSolver.Count(n, kinds + 1, clues, 2) > 1) clues.Insert(i, removed);
            }

            // The pet that is asked for is not named with its owner in a clue.
            List<int> open = Enumerable.Range(n, n).Where(p => !clues.Any(c => c.Second == null && c.First.Same && c.First.First < n && c.First.Second == p)).ToList();
            int target = random.Pick(open.Count > 0 ? open : Enumerable.Range(n, n).ToList());
            string answer = names[0][owner[target]];
            StringBuilder sb = new StringBuilder("Logic puzzle. There are ").Append(n).Append(" people: ").Append(CaseKit.Series(names[0])).Append(". Each of them has exactly one of each of these, and no two people share one:\n\n");
            string[] heads = new string[] { "", "pet", "color of the house", "job", "favorite drink" };
            for (int k = 1; k <= kinds; k++) sb.Append("- ").Append(heads[k]).Append(": ").Append(String.Join(", ", names[k])).Append('\n');
            sb.Append("\nClues:\n");
            for (int i = 0; i < clues.Count; i++) sb.Append(i + 1).Append(". ").Append(Tell(clues[i], names, n)).Append('\n');
            if (clues.Any(c => c.Second != null && !c.Either)) sb.Append("\nA clue with \"if\" says nothing about the case that its first part is false.\n");
            sb.Append("\nWho owns the ").Append(names[1][target - n]).Append("? Work it out, then give the name on a final line in the form ANSWER: <name>.");
            CaseInstance ret = LevelKit.Answered(context, level, sb.ToString(), "Working through the clues leaves one consistent assignment.\nANSWER: " + answer, "choice", answer, String.Join(",", names[0].OrderBy(p => p, StringComparer.Ordinal)));
            ret.Parameters["size"] = CaseKit.I(n);
            ret.Parameters["items"] = CaseKit.I(n * kinds);
            ret.Parameters["clues"] = CaseKit.I(clues.Count);
            return ret;
        }

        private static GridAtom Atom(SeededRandom random, int[] owner, int n)
        {
            int a = random.Next(owner.Length - n);
            int b = random.Range((a / n + 1) * n, owner.Length - 1);
            // As many true links as false ones, so that a join does not give away which part is true.
            if (random.Next(2) == 0) b = Enumerable.Range(b / n * n, n).First(i => owner[i] == owner[a]);
            return new GridAtom(a, b, random.Next(4) > 0);
        }

        private static bool Holds(int[] owner, GridAtom a)
        {
            return owner[a.First] == owner[a.Second] == a.Same;
        }

        private static string Tell(GridRule r, string[][] names, int n)
        {
            string first = Tell(r.First, names, n);
            string text = r.Second == null ? first : r.Either ? "exactly one of these two statements is true: " + first + "; " + Tell(r.Second, names, n) : "if " + first + ", then " + Tell(r.Second, names, n);
            return Char.ToUpperInvariant(text[0]) + text.Substring(1) + ".";
        }

        private static string Tell(GridAtom a, string[][] names, int n)
        {
            string x = names[a.First / n][a.First % n];
            string y = names[a.Second / n][a.Second % n];
            string who = new string[] { x, "the owner of the " + x, "the person in the " + x + " house", "the " + x }[a.First / n];
            string[] yes = new string[] { "owns the " + y, "lives in the " + y + " house", "is the " + y, "likes " + y + " best" };
            string[] no = new string[] { "does not own the " + y, "does not live in the " + y + " house", "is not the " + y, "does not like " + y + " best" };
            return who + " " + (a.Same ? yes : no)[a.Second / n - 1];
        }
    }
}

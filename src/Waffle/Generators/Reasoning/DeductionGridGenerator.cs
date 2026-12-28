namespace Waffle.Generators.Reasoning
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Reasoning.Levels;
    using Waffle.Generators.Text;

    /// <summary>
    /// reasoning.deduction.grid: a logic grid puzzle (people, pets, house colors) of size 3 to 5 with clues added
    /// until exactly one assignment fits, then pruned of redundant clues. The answer is the owner of one pet.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class DeductionGridGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningDeductionGrid"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            List<int> sizes = context.GetIntList("sizes", new List<int> { 3, 4, 5 });
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { GridPuzzles.Case(context, level) };
            int n = level > 0 ? sizes[0] : sizes[context.Variant % sizes.Count];
            if (n < 3 || n > 5) throw new ArgumentException("deduction grid size must be 3 to 5.");
            List<string> people = context.Random.Sample(WordBank.Names, n);
            List<string> pets = context.Random.Sample(WordBank.Pets, n);
            List<string> colors = context.Random.Sample(WordBank.Colors, n);
            int[] petOf = context.Random.Shuffle(Enumerable.Range(0, n)).ToArray();
            int[] colorOf = context.Random.Shuffle(Enumerable.Range(0, n)).ToArray();

            List<GridClue> pool = new List<GridClue>();
            for (int p = 0; p < n; p++)
            {
                for (int k = 0; k < n; k++)
                {
                    pool.Add(new GridClue { Kind = 0, A = p, B = k, Positive = petOf[p] == k });
                    pool.Add(new GridClue { Kind = 1, A = p, B = k, Positive = colorOf[p] == k });
                }
            }
            for (int c = 0; c < n; c++)
            {
                for (int k = 0; k < n; k++)
                {
                    int owner = Array.IndexOf(colorOf, c);
                    pool.Add(new GridClue { Kind = 2, A = c, B = k, Positive = petOf[owner] == k });
                }
            }
            // Prefer negative and linking clues: positives about people are kept rarer so the puzzle needs deduction.
            pool = context.Random.Shuffle(pool.Where(x => !(x.Positive && x.Kind != 2) || context.Random.Next(3) == 0));

            List<int[]> perms = Permutations(n);
            List<GridClue> chosen = new List<GridClue>();
            foreach (GridClue clue in pool)
            {
                chosen.Add(clue);
                if (CountSolutions(perms, chosen, 2) == 1) break;
            }
            if (CountSolutions(perms, chosen, 2) != 1) throw new InvalidOperationException("deduction grid: clues do not give a unique solution.");
            for (int i = chosen.Count - 1; i >= 0; i--)
            {
                GridClue removed = chosen[i];
                chosen.RemoveAt(i);
                if (CountSolutions(perms, chosen, 2) != 1) chosen.Insert(i, removed);
            }

            int targetPet = context.Random.Next(n);
            string answer = people[Array.IndexOf(petOf, targetPet)];
            StringBuilder sb = new StringBuilder();
            sb.Append("Logic puzzle. There are ").Append(n).Append(" people: ").Append(CaseKit.Series(people)).Append(". ");
            sb.Append("Each owns exactly one pet (").Append(CaseKit.Series(pets.Select(x => "a " + x).ToList())).Append(") ");
            sb.Append("and lives in exactly one house color (").Append(CaseKit.Series(colors)).Append("). No two people share a pet or a color.\n\nClues:\n");
            int num = 1;
            foreach (GridClue clue in chosen) sb.Append(num++).Append(". ").Append(Describe(clue, people, pets, colors)).Append('\n');
            sb.Append("\nWho owns the ").Append(pets[targetPet]).Append("? Work it out, then give the name on a final line in the form ANSWER: <name>.");

            CaseInstance c0 = CaseKit.Single(context, null, null, sb.ToString(), "Working through the clues leaves one consistent assignment.\nANSWER: " + answer);
            c0.Parameters["size"] = CaseKit.I(n);
            c0.Parameters["clues"] = CaseKit.I(chosen.Count);
            if (level > 0) c0.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(c0, "exactAnswer", CaseKit.Exact("owner", null, answer));
            return new List<CaseInstance> { c0 };
        }

        private static string Describe(GridClue c, List<string> people, List<string> pets, List<string> colors)
        {
            if (c.Kind == 0) return people[c.A] + (c.Positive ? " owns the " : " does not own the ") + pets[c.B] + ".";
            if (c.Kind == 1) return people[c.A] + (c.Positive ? " lives in the " : " does not live in the ") + colors[c.B] + " house.";
            return "The person in the " + colors[c.A] + " house " + (c.Positive ? "owns the " : "does not own the ") + pets[c.B] + ".";
        }

        private static int CountSolutions(List<int[]> perms, List<GridClue> clues, int stopAt)
        {
            int count = 0;
            foreach (int[] pet in perms)
            {
                bool ok = true;
                foreach (GridClue c in clues)
                    if (c.Kind == 0 && (pet[c.A] == c.B) != c.Positive) { ok = false; break; }
                if (!ok) continue;
                foreach (int[] color in perms)
                {
                    bool fits = true;
                    foreach (GridClue c in clues)
                    {
                        if (c.Kind == 1 && (color[c.A] == c.B) != c.Positive) { fits = false; break; }
                        if (c.Kind == 2 && (pet[Array.IndexOf(color, c.A)] == c.B) != c.Positive) { fits = false; break; }
                    }
                    if (fits && ++count >= stopAt) return count;
                }
            }
            return count;
        }

        private static List<int[]> Permutations(int n)
        {
            List<int[]> ret = new List<int[]>();
            Permute(Enumerable.Range(0, n).ToArray(), 0, ret);
            return ret;
        }

        private static void Permute(int[] a, int k, List<int[]> ret)
        {
            if (k == a.Length)
            {
                ret.Add((int[])a.Clone());
                return;
            }
            for (int i = k; i < a.Length; i++)
            {
                int t = a[k]; a[k] = a[i]; a[i] = t;
                Permute(a, k + 1, ret);
                t = a[k]; a[k] = a[i]; a[i] = t;
            }
        }
    }
}

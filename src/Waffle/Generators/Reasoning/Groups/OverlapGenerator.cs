namespace Waffle.Generators.Reasoning.Groups
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// reasoning.sets.overlap: people in three or four courses, numbers about some of the overlaps, and a question about another one. The
    /// statements settle the answer, and without any one of them they would not. Levels 1 to 5: three courses with 4, 5 and 6
    /// statements, and four courses with 7 and 9.
    /// </summary>
    public class OverlapGenerator : ICaseGenerator
    {
        private static readonly int[] _Groups = new int[] { 3, 3, 3, 4, 4 };
        private static readonly int[] _Statements = new int[] { 4, 5, 6, 7, 9 };
        private static readonly string[] _Courses = new string[] { "yoga", "chess", "pottery", "Spanish", "drawing", "first aid", "baking", "guitar" };
        private const long _Prime = 1000000007;

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningOverlap"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Groups.Length);
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                CaseInstance? c = Try(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("reasoning.sets.overlap: no statements found.");
        }

        private static CaseInstance? Try(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int groups = _Groups[level - 1];
            List<string> courses = random.Sample(_Courses, groups);
            List<GroupStatement> bank = Bank(courses);
            GroupStatement asked = random.Pick(bank);
            GroupStatement everybody = new GroupStatement("live in the house", Enumerable.Repeat(true, 1 << groups).ToArray());
            List<GroupStatement> order = random.Shuffle(bank.Where(b => !b.Parts.SequenceEqual(asked.Parts)));
            List<GroupStatement> told = new List<GroupStatement> { everybody };
            foreach (GroupStatement s in order)
            {
                if (Settles(told, asked)) break;
                told.Add(s);
            }
            if (!Settles(told, asked)) return null;
            for (int i = told.Count - 1; i >= 0; i--)
            {
                List<GroupStatement> without = told.Where((t, k) => k != i).ToList();
                if (Settles(without, asked)) told = without;
            }
            if (told.Count != _Statements[level - 1]) return null;

            int[] sizes = new int[1 << groups];
            for (int i = 0; i < sizes.Length; i++) sizes[i] = random.Range(2, BitOperations.PopCount((uint)i) > 1 ? 8 : 18);
            int Count(GroupStatement s)
            {
                return Enumerable.Range(0, sizes.Length).Where(i => s.Parts[i]).Sum(i => sizes[i]);
            }

            int key = Count(asked);
            List<GroupStatement> shown = told.Where(t => t != everybody).ToList();
            string intro = told.Contains(everybody) ? "There are " + CaseKit.I(sizes.Sum()) + " people in our house, and some of them take courses: " : "Some of the people in our house take courses: ";
            string prompt = intro + CaseKit.Series(courses) + ". Nobody is counted twice within a number below.\n\n" + String.Join("\n", shown.Select(s => "- " + CaseKit.I(Count(s)) + " people " + s.Who + "."))
                + "\n\nA statement says nothing about courses that it does not mention: whoever takes two courses may take others as well, unless it says otherwise.\n\nHow many people " + asked.Who + "? The numbers settle it. Work it out, then give the number on a final line in the form ANSWER: <number>.";
            int slip = key + random.Range(1, 4);
            CaseInstance c = LevelKit.Answered(context, level, prompt, "ANSWER: " + CaseKit.I(key), "number", CaseKit.I(key), null);
            CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + CaseKit.I(slip));
            c.Parameters["courses"] = CaseKit.I(groups);
            c.Parameters["statements"] = CaseKit.I(told.Count);
            return c;
        }

        // Everything that a statement or the question may be about.
        private static List<GroupStatement> Bank(List<string> courses)
        {
            int n = courses.Count;
            int parts = 1 << n;
            List<GroupStatement> ret = new List<GroupStatement>();
            void Add(string who, Func<int, bool> counts)
            {
                ret.Add(new GroupStatement(who, Enumerable.Range(0, parts).Select(counts).ToArray()));
            }

            Add("take none of the courses", p => p == 0);
            Add("take exactly one course", p => BitOperations.PopCount((uint)p) == 1);
            Add("take exactly two courses", p => BitOperations.PopCount((uint)p) == 2);
            Add("take two or more courses", p => BitOperations.PopCount((uint)p) >= 2);
            Add("take all " + (n == 3 ? "three" : "four") + " courses", p => p == parts - 1);
            for (int i = 0; i < n; i++)
            {
                int a = 1 << i;
                Add("take " + courses[i], p => (p & a) != 0);
                Add("take " + courses[i] + " and no other course", p => p == a);
                for (int j = 0; j < n; j++)
                {
                    int b = 1 << j;
                    if (i == j) continue;
                    Add("take " + courses[i] + " but not " + courses[j], p => (p & a) != 0 && (p & b) == 0);
                    if (j < i) continue;
                    Add("take both " + courses[i] + " and " + courses[j], p => (p & a) != 0 && (p & b) != 0);
                    Add("take " + courses[i] + " or " + courses[j] + " or both", p => (p & (a | b)) != 0);
                    Add("take exactly two courses, namely " + courses[i] + " and " + courses[j], p => p == (a | b));
                }
            }
            return ret;
        }

        // Whether the numbers of some statements fix the number of another: it is a sum of multiples of theirs. Calculated modulo a prime that
        // is larger than every determinant of 16 rows of zeros and ones, so it is exact.
        private static bool Settles(List<GroupStatement> told, GroupStatement asked)
        {
            return Rank(told) == Rank(told.Append(asked).ToList());
        }

        private static int Rank(List<GroupStatement> rows)
        {
            List<long[]> m = rows.Select(r => r.Parts.Select(p => p ? 1L : 0L).ToArray()).ToList();
            int rank = 0;
            for (int col = 0; m.Count > 0 && col < m[0].Length && rank < m.Count; col++)
            {
                int pivot = m.FindIndex(rank, r => r[col] != 0);
                if (pivot < 0) continue;
                long[] top = m[pivot];
                m[pivot] = m[rank];
                m[rank] = top;
                long inverse = (long)BigInteger.ModPow(top[col], _Prime - 2, _Prime);
                for (int r = rank + 1; r < m.Count; r++)
                {
                    long factor = m[r][col] * inverse % _Prime;
                    if (factor == 0) continue;
                    for (int k = col; k < top.Length; k++) m[r][k] = ((m[r][k] - factor * top[k]) % _Prime + _Prime) % _Prime;
                }
                rank++;
            }
            return rank;
        }
    }
}

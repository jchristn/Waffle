namespace Waffle.Generators.Reasoning.Repair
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
    /// reasoning.table.repair: a table that was copied with mistakes, the rules of the right one and what went wrong. Numbers
    /// were replaced, rows were shifted by a cell, numbers of two rows were exchanged and two rows changed places. A complete
    /// search proves that one table is right, and the question asks for one of its columns. Levels 1 to 5 have 4 to 12 rows
    /// and 1 to 6 damages beside the two rows.
    /// </summary>
    public class RepairGenerator : ICaseGenerator
    {
        private static readonly int[] _Rows = new int[] { 4, 5, 7, 9, 12 };
        private static readonly int[] _Columns = new int[] { 3, 4, 4, 5, 6 };
        private static readonly int[] _Wrong = new int[] { 1, 1, 2, 2, 2 };
        private static readonly int[] _Shifted = new int[] { 0, 1, 1, 2, 3 };
        private static readonly int[] _Exchanged = new int[] { 0, 0, 1, 1, 1 };
        private static readonly string[] _Fruits = new string[] { "apples", "pears", "plums", "figs", "grapes", "melons", "lemons", "cherries" };
        private static readonly string[] _Counts = new string[] { "no", "one", "two", "three" };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningRepair"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Rows.Length);
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                CaseInstance? c = Build(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("reasoning.table.repair: no table found.");
        }

        private static CaseInstance? Build(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int rows = _Rows[level - 1];
            int columns = _Columns[level - 1];
            int wrong = _Wrong[level - 1];
            int shifted = _Shifted[level - 1];
            int exchanged = _Exchanged[level - 1];
            List<string> names = random.Sample(WordBank.Names, rows);
            List<string> fruits = random.Sample(_Fruits, columns);
            // No number is as small as the place of a row, so that a numbered answer cannot be misread.
            List<int[]> right = Enumerable.Range(0, rows).Select(r => Enumerable.Range(0, columns).Select(c => random.Range(13, 99)).ToArray()).Select(r => r.Append(r.Sum()).ToArray()).OrderByDescending(r => r[columns]).ToList();
            if (right.Select(r => r[columns]).Distinct().Count() < rows) return null;
            int[] sums = Enumerable.Range(0, columns + 1).Select(c => right.Sum(r => r[c])).ToArray();

            List<int[]> damaged = right.Select(r => (int[])r.Clone()).ToList();
            List<int> hit = random.Sample(Enumerable.Range(0, rows).ToList(), wrong + shifted + 2 * exchanged);
            int asked = random.Next(columns);
            for (int i = 0; i < wrong; i++)
            {
                // One wrong number is in the column that is asked for. From level 3 on another can be a total.
                int c = i == 0 ? asked : random.Next(columns + 1);
                int value = c == columns ? right[hit[i]][c] + random.Pick(new int[] { -20, -10, -9, 9, 10, 20 }) : random.Range(13, 99);
                if (value == right[hit[i]][c]) return null;
                damaged[hit[i]][c] = value;
            }
            foreach (int r in hit.Skip(wrong).Take(shifted))
            {
                int[] row = right[r];
                damaged[r] = row.Skip(columns - 1).Take(1).Concat(row.Take(columns - 1)).Append(row[columns]).ToArray();
                if (damaged[r][asked] == row[asked]) return null;
            }
            for (int i = 0; i < exchanged; i++)
            {
                int a = hit[wrong + shifted + 2 * i];
                int b = hit[wrong + shifted + 2 * i + 1];
                int c = random.Next(columns);
                if (right[a][c] == right[b][c]) return null;
                damaged[a][c] = right[b][c];
                damaged[b][c] = right[a][c];
            }
            List<int> order = Enumerable.Range(0, rows).ToList();
            List<int> two = random.Sample(order, 2);
            order[two[0]] = two[1];
            order[two[1]] = two[0];
            damaged = order.Select(r => damaged[r]).ToList();
            if (new RepairSolver(damaged, sums, shifted, exchanged).Count() != 1) return null;

            string expected = Column(right, asked);
            string copied = Column(damaged, asked);
            // Sorting the copy by its totals is not enough.
            if (copied == expected || Column(damaged.OrderByDescending(r => r[columns]).ToList(), asked) == expected) return null;
            string prompt = Prompt(names, order, fruits, damaged, sums, wrong, shifted, exchanged)
                + "\n\nExactly one table fits all of this. Which numbers stand in the column " + fruits[asked] + " of the right table, from top to bottom and without the row All? Work it out, then give these " + rows + " numbers on a final line in the form ANSWER: <number>, <number>, ...";
            string options = String.Join(",", right.Concat(damaged).SelectMany(r => r).Concat(sums).Distinct().Order());
            CaseInstance ret = LevelKit.Answered(context, level, prompt, "ANSWER: " + expected.Replace(",", ", ", StringComparison.Ordinal), "sequence", expected, options);
            ret.Parameters["rows"] = CaseKit.I(rows);
            ret.Parameters["damages"] = CaseKit.I(wrong + shifted + exchanged + 1);
            CaseKit.Flaw(CaseKit.Turn(ret), LevelKit.Guesser, "ANSWER: " + copied.Replace(",", ", ", StringComparison.Ordinal));
            return ret;
        }

        private static string Prompt(List<string> names, List<int> order, List<string> fruits, List<int[]> damaged, int[] sums, int wrong, int shifted, int exchanged)
        {
            int columns = fruits.Count;
            StringBuilder sb = new StringBuilder("This table shows how many crates of fruit the stalls of a market sold. It was copied by hand, and mistakes were made.\n\n");
            sb.Append("| Stall | ").Append(String.Join(" | ", fruits)).Append(" | Total |\n|---").Append(String.Concat(Enumerable.Repeat("|---", columns + 1))).Append("|\n");
            for (int r = 0; r < order.Count; r++) sb.Append("| ").Append(names[order[r]]).Append(" | ").Append(String.Join(" | ", damaged[r])).Append(" |\n");
            sb.Append("| All | ").Append(String.Join(" | ", sums)).Append(" |\n");
            sb.Append("\nIn the right table:\n\n- The Total of each stall is the sum of the other numbers in its row.\n- The row All holds the sum of each column, the column Total included. This row was copied without a mistake.\n- The stalls are sorted by their Total, with the largest at the top. No two stalls have the same Total.");
            sb.Append("\n\nThese mistakes were made, and no others:\n\n");
            if (shifted > 0) sb.Append("- In exactly ").Append(_Counts[shifted]).Append(shifted == 1 ? " row" : " rows").Append(", the numbers of the fruits moved one cell to the right, and the number of the last fruit went to the first fruit. The name and the Total stayed where they were.\n");
            sb.Append("- In exactly ").Append(_Counts[wrong]).Append(wrong == 1 ? " row, one number was replaced by a wrong one. It can be the number of a fruit or the Total.\n" : " rows, one number was replaced by a wrong one. In each of these rows it can be the number of a fruit or the Total.\n");
            if (exchanged > 0) sb.Append("- Exactly once, two rows exchanged their numbers of the same fruit. The rest of these two rows stayed as it was.\n");
            if (shifted + exchanged > 0) sb.Append("- No row was hit by more than one of the mistakes above.\n");
            return sb.Append("- After that, exactly two rows changed places as a whole, with name, numbers and Total.").ToString();
        }

        private static string Column(List<int[]> rows, int column)
        {
            return String.Join(",", rows.Select(r => CaseKit.I(r[column])));
        }
    }
}

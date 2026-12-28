namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;

    /// <summary>
    /// Repairs a table from its text alone: undoes the stated mistakes in every row and cell where they can have been made,
    /// and keeps the tables that meet all rules.
    /// </summary>
    internal static class RepairReader
    {
        internal static string Solve(string prompt)
        {
            List<string> tables = Tables(prompt);
            if (tables.Count != 1) throw new InvalidOperationException(tables.Count + " tables fit");
            string[] head = Cells(prompt.Split('\n').First(l => l.StartsWith("| ", StringComparison.Ordinal)));
            int column = Array.IndexOf(head, HardCases.One(prompt, "in the column (\\w+) of the right table"));
            return String.Join(", ", tables[0].Split('\n').Select(r => r.Split(' ')[column]));
        }

        // Every right table that the damaged one can come from, as lines of a name and numbers.
        internal static List<string> Tables(string prompt)
        {
            List<string[]> lines = prompt.Split('\n').Where(l => l.StartsWith("| ", StringComparison.Ordinal)).Skip(1).Select(Cells).ToList();
            int[] sums = lines[^1].Skip(1).Select(c => Int32.Parse(c, CultureInfo.InvariantCulture)).ToArray();
            string[] names = lines.SkipLast(1).Select(l => l[0]).ToArray();
            int[][] rows = lines.SkipLast(1).Select(l => l.Skip(1).Select(c => Int32.Parse(c, CultureInfo.InvariantCulture)).ToArray()).ToArray();
            int shifted = Count(prompt, "In exactly (\\w+) rows?, the numbers of the fruits moved");
            int wrong = Count(prompt, "In exactly (\\w+) rows?, one number was replaced");
            bool exchanged = prompt.Contains("two rows exchanged their numbers", StringComparison.Ordinal);
            HashSet<string> found = new HashSet<string>(StringComparer.Ordinal);
            foreach (int[] shift in Choose(rows.Length, shifted))
            {
                int[][] back = rows.Select((r, i) => shift.Contains(i) ? r.Skip(1).Take(r.Length - 2).Append(r[0]).Append(r[^1]).ToArray() : (int[])r.Clone()).ToArray();
                if (!exchanged) Correct(names, back, shift, sums, wrong, found);
                for (int a = 0; exchanged && a < rows.Length; a++)
                    for (int b = a + 1; b < rows.Length; b++)
                        for (int c = 0; c < sums.Length - 1; c++)
                        {
                            if (shift.Contains(a) || shift.Contains(b) || back[a][c] == back[b][c]) continue;
                            Exchange(back, a, b, c);
                            if (Off(back[a]) == 0 && Off(back[b]) == 0) Correct(names, back, shift.Append(a).Append(b).ToArray(), sums, wrong, found);
                            Exchange(back, a, b, c);
                        }
            }
            return found.ToList();
        }

        private static void Exchange(int[][] rows, int a, int b, int column)
        {
            int kept = rows[a][column];
            rows[a][column] = rows[b][column];
            rows[b][column] = kept;
        }

        private static int Off(int[] row)
        {
            return row[^1] - row.Take(row.Length - 1).Sum();
        }

        // The rows that do not add up each hold one wrong number, and no other mistake.
        private static void Correct(string[] names, int[][] rows, int[] hit, int[] sums, int wrong, HashSet<string> found)
        {
            int[] bad = Enumerable.Range(0, rows.Length).Where(r => Off(rows[r]) != 0).ToArray();
            if (bad.Length != wrong || bad.Any(hit.Contains)) return;
            for (int way = 0; way < (int)Math.Pow(sums.Length, wrong); way++)
            {
                int[][] fixedRows = rows.Select(r => (int[])r.Clone()).ToArray();
                int rest = way;
                foreach (int r in bad)
                {
                    int c = rest % sums.Length;
                    rest /= sums.Length;
                    fixedRows[r][c] += c == sums.Length - 1 ? -Off(rows[r]) : Off(rows[r]);
                }
                if (Enumerable.Range(0, sums.Length).Any(c => fixedRows.Sum(r => r[c]) != sums[c])) continue;
                int[] order = Enumerable.Range(0, rows.Length).OrderByDescending(r => fixedRows[r][^1]).ToArray();
                // Two rows changed places, and all totals differ.
                if (order.Where((r, i) => r != i).Count() != 2 || fixedRows.Select(r => r[^1]).Distinct().Count() < rows.Length) continue;
                found.Add(String.Join("\n", order.Select(r => names[r] + " " + String.Join(" ", fixedRows[r]))));
            }
        }

        private static IEnumerable<int[]> Choose(int count, int size)
        {
            if (size < 1) return new List<int[]> { Array.Empty<int>() };
            return Choose(count, size - 1).SelectMany(c => Enumerable.Range(c.Length < 1 ? 0 : c[^1] + 1, count - (c.Length < 1 ? 0 : c[^1] + 1)).Select(n => c.Append(n).ToArray()));
        }

        private static int Count(string prompt, string pattern)
        {
            string[]? g = HardCases.Groups(prompt, ".*" + pattern + ".*");
            return g == null ? 0 : Array.IndexOf(new string[] { "zero", "one", "two", "three" }, g[0]);
        }

        private static string[] Cells(string line)
        {
            return line.Trim('|', ' ').Split(" | ");
        }
    }
}

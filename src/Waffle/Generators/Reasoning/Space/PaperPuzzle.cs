namespace Waffle.Generators.Reasoning.Space
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Reasoning.State;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// A sheet of squared paper is folded, punched through all layers in between and at the end, and unfolded. Which of its
    /// squares have a hole? The generator follows every square of the sheet.
    /// </summary>
    internal static class PaperPuzzle
    {
        private const string _Letters = "ABCDEFGHIJKL";
        private static readonly int[] _Columns = new int[] { 6, 7, 8, 9, 10 };
        private static readonly int[] _Rows = new int[] { 6, 7, 8, 9, 10 };
        private static readonly int[] _Folds = new int[] { 2, 3, 4, 5, 7 };
        private static readonly int[] _Punches = new int[] { 1, 1, 2, 3, 4 };
        private static readonly int[] _Fewest = new int[] { 3, 4, 6, 9, 14 };
        private static readonly int[] _Most = new int[] { 4, 8, 12, 16, 24 };

        internal static StateProblem? Build(SeededRandom random, int level)
        {
            int columns = _Columns[level - 1] + random.Next(3);
            int rows = _Rows[level - 1] + random.Next(3);
            // Where each square of the sheet lies now. The index is the square, in the order of the rows.
            int[] column = Enumerable.Range(0, columns * rows).Select(i => i % columns).ToArray();
            int[] row = Enumerable.Range(0, columns * rows).Select(i => i / columns).ToArray();
            List<string> actions = Enumerable.Repeat("fold", _Folds[level - 1] - 1).Concat(Enumerable.Repeat("punch", _Punches[level - 1] - 1)).ToList();
            // The first action is a fold, the last one a punch, and no two punches follow each other.
            actions = random.Shuffle(actions).Prepend("fold").Append("punch").ToList();
            if (Enumerable.Range(1, actions.Count - 1).Any(i => actions[i] == "punch" && actions[i - 1] == "punch")) return null;
            HashSet<int> holes = new HashSet<int>();
            List<string> punched = new List<string>();
            StringBuilder sb = new StringBuilder("A sheet of squared paper lies on a table. It has ").Append(columns).Append(" columns, A to ").Append(_Letters[columns - 1]).Append(" from left to right, and ").Append(rows).Append(" rows, 1 to ").Append(rows)
                .Append(" from top to bottom. The table has the same squares with the same names below the sheet. The names on the table stay where they are when the paper moves, and every step below uses the names on the table."
                    + "\n\nFolding a part of the paper over means that all of its layers are turned over the fold line like the page of a book, and come to lie on the squares on the other side of the line, each as far from the line as before. The rest of the paper does not move. A hole goes through all layers of paper that lie on that square of the table.\n\nThen this happens, in this order:\n\n");
            for (int i = 0; i < actions.Count; i++)
            {
                sb.Append(i + 1).Append(". ");
                if (actions[i] == "fold")
                {
                    string? fold = Fold(random, column, row);
                    if (fold == null) return null;
                    sb.Append(fold).Append('\n');
                    continue;
                }
                int c = random.Range(column.Min(), column.Max());
                int r = random.Range(row.Min(), row.Max());
                foreach (int s in Enumerable.Range(0, column.Length).Where(s => column[s] == c && row[s] == r)) holes.Add(s);
                punched.Add(Square(c, r));
                sb.Append("A hole is punched through all layers at ").Append(Square(c, r)).Append(".\n");
            }
            if (holes.Count < _Fewest[level - 1] || holes.Count > _Most[level - 1]) return null;
            sb.Append(actions.Count + 1).Append(". The paper is unfolded completely and lies as it did at the start.\n\nWhich squares of the sheet have a hole now? Work it out, then name all of them on a final line in the form ANSWER: <square>, <square>, ... with names such as B3.");
            string options = String.Join(",", Enumerable.Range(0, column.Length).Select(s => Square(s % columns, s / columns)));
            return new StateProblem(sb.ToString(), "set", String.Join(",", holes.Order().Select(s => Square(s % columns, s / columns))), String.Join(",", punched.Distinct()), options);
        }

        // Fold a part of the paper that is not larger than the rest.
        private static string? Fold(SeededRandom random, int[] column, int[] row)
        {
            int side = random.Next(4);
            int[] along = side < 2 ? column : row;
            int first = along.Min();
            int last = along.Max();
            int size = last - first + 1;
            if (size < 2) return null;
            int part = random.Range(Math.Max(1, size / 4), size / 2);
            bool low = side % 2 == 0;
            // The line lies between this column or row and the next one.
            int line = low ? first + part - 1 : last - part;
            for (int i = 0; i < along.Length; i++)
                if (low ? along[i] <= line : along[i] > line) along[i] = 2 * line + 1 - along[i];
            return side switch
            {
                0 => "The paper to the left of the line between columns " + _Letters[line] + " and " + _Letters[line + 1] + " is folded over to the right.",
                1 => "The paper to the right of the line between columns " + _Letters[line] + " and " + _Letters[line + 1] + " is folded over to the left.",
                2 => "The paper above the line between rows " + (line + 1) + " and " + (line + 2) + " is folded over downward.",
                _ => "The paper below the line between rows " + (line + 1) + " and " + (line + 2) + " is folded over upward."
            };
        }

        private static string Square(int column, int row)
        {
            return _Letters[column] + CaseKit.I(row + 1);
        }
    }
}

namespace Waffle.Generators.Reasoning.Space
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Generators.Reasoning.State;
    using Waffle.Hashing;

    /// <summary>
    /// Things on the squares of a board, one on each, and clues that leave one arrangement. A clue that is not needed is
    /// removed, and few clues name neighbors, so that the whole board has to be worked out together.
    /// </summary>
    internal static class BoardPuzzle
    {
        private static readonly int[] _Columns = new int[] { 3, 3, 4, 4, 5 };
        private static readonly int[] _Rows = new int[] { 2, 3, 3, 4, 4 };
        private static readonly string[] _Things = new string[] { "bell", "book", "brush", "candle", "clock", "coin", "compass", "cup", "drum", "globe", "hammer", "kite", "lamp", "locket", "magnet", "marble", "mask", "ribbon", "spoon", "stone", "vase", "whistle" };

        internal static StateProblem? Build(SeededRandom random, int level)
        {
            int columns = _Columns[level - 1];
            int rows = _Rows[level - 1];
            int count = columns * rows;
            // The number of a thing is its square.
            List<string> things = random.Sample(_Things, count);
            BoardSolver solver = new BoardSolver(columns, rows);
            List<BoardClue> pool = new List<BoardClue>();
            foreach (BoardClueEnum kind in Enum.GetValues<BoardClueEnum>())
            {
                List<BoardClue> held = new List<BoardClue>();
                for (int a = 0; a < count; a++)
                    for (int b = 0; b < count; b++)
                    {
                        BoardClue c = new BoardClue(kind, a, b);
                        if (c.Single ? a == b && c.Holds(a, a, columns, rows) : a != b && !(a > b && Mutual(kind)) && c.Holds(a, b, columns, rows)) held.Add(c);
                    }
                bool near = kind == BoardClueEnum.RightOf || kind == BoardClueEnum.Below || kind == BoardClueEnum.CornerSquare;
                pool.AddRange(random.Sample(held, Math.Min(held.Count, near ? 1 + level / 2 : kind == BoardClueEnum.Edge ? 1 : 2 * count)));
            }
            List<BoardClue> clues = random.Shuffle(pool);
            if (!solver.Unique(clues)) return null;
            // Remove many at once first, then one by one.
            for (int size = clues.Count / 2; size > 0; size /= 2)
                for (int at = 0; at < clues.Count;)
                {
                    List<BoardClue> fewer = clues.Where((c, i) => i < at || i >= at + size).ToList();
                    if (solver.Unique(fewer)) clues = fewer;
                    else at += size;
                }
            StringBuilder sb = new StringBuilder("A board has ").Append(rows).Append(" rows with ").Append(columns).Append(" squares each. On every square lies exactly one of these things: ").Append(String.Join(", ", things.Order(StringComparer.Ordinal))).Append(". The board is seen from above, with row 1 at the top and column 1 at the left.\n\n");
            foreach (BoardClue c in random.Shuffle(clues))
            {
                // Where a clue holds both ways, the order of the two things must not tell anything about their squares.
                bool turned = Mutual(c.Kind) && random.Next(2) == 0;
                sb.Append("- ").Append(c.Say(things[turned ? c.Second : c.First], things[turned ? c.First : c.Second])).Append('\n');
            }
            sb.Append("\nExactly one arrangement fits. Where is everything? Work it out, then name all ").Append(count).Append(" things on a final line, row by row from the top and from left to right in each row, in the form ANSWER: <thing>, <thing>, ...");
            List<string> slip = new List<string>(things);
            slip.Reverse(random.Next(count - 1), 2);
            return new StateProblem(sb.ToString(), "sequence", String.Join(",", things), String.Join(",", slip), String.Join(",", things.Order(StringComparer.Ordinal)));
        }

        private static bool Mutual(BoardClueEnum kind)
        {
            return kind == BoardClueEnum.Corner || kind == BoardClueEnum.SameRow || kind == BoardClueEnum.SameColumn || kind == BoardClueEnum.Apart;
        }
    }
}

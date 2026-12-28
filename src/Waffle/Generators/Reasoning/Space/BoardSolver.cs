namespace Waffle.Generators.Reasoning.Space
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;

    /// <summary>
    /// Counts the ways to place things on a board, one on each square, so that all clues hold. Every thing keeps the set of
    /// squares that are left for it, as bits.
    /// </summary>
    internal sealed class BoardSolver
    {
        private const int _MostNodes = 20000;
        private readonly int _Count;
        private readonly int _Columns;
        private readonly int _Rows;
        // For each kind of clue, the squares of the first thing and then those of the second: what is left for the other one.
        private readonly int[][] _Allowed;
        private int _Nodes;

        internal BoardSolver(int columns, int rows)
        {
            _Columns = columns;
            _Rows = rows;
            _Count = columns * rows;
            _Allowed = Enum.GetValues<BoardClueEnum>().Select(kind => new BoardClue(kind, 0, 1)).Select(clue => Enumerable.Range(0, 2 * _Count).Select(i =>
            {
                int ret = 0;
                for (int other = 0; other < _Count; other++)
                    if (i < _Count ? clue.Holds(i, other, columns, rows) : clue.Holds(other, i - _Count, columns, rows)) ret |= 1 << other;
                return ret;
            }).ToArray()).ToArray();
        }

        // Whether exactly one arrangement fits. A search that takes too long counts as not proven.
        internal bool Unique(IReadOnlyList<BoardClue> clues)
        {
            _Nodes = 0;
            int[] left = new int[_Count];
            Array.Fill(left, (1 << _Count) - 1);
            foreach (BoardClue c in clues.Where(c => c.Single))
                for (int square = 0; square < _Count; square++)
                    if (!c.Holds(square, square, _Columns, _Rows)) left[c.First] &= ~(1 << square);
            return Count(left, clues.Where(c => !c.Single).ToArray()) == 1 && _Nodes <= _MostNodes;
        }

        private int Count(int[] left, BoardClue[] clues)
        {
            if (++_Nodes > _MostNodes) return 2;
            if (!Narrow(left, clues)) return 0;
            int thing = -1;
            for (int i = 0; i < _Count; i++)
                if (BitOperations.PopCount((uint)left[i]) > 1 && (thing < 0 || BitOperations.PopCount((uint)left[i]) < BitOperations.PopCount((uint)left[thing]))) thing = i;
            if (thing < 0) return 1;
            int found = 0;
            for (int squares = left[thing]; squares != 0 && found < 2; squares &= squares - 1)
            {
                int[] next = (int[])left.Clone();
                next[thing] = squares & -squares;
                found += Count(next, clues);
            }
            return found;
        }

        // Remove squares that cannot be right until nothing changes. False when a thing has no square left.
        private bool Narrow(int[] left, BoardClue[] clues)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (BoardClue c in clues)
                {
                    int[] allowed = _Allowed[(int)c.Kind];
                    int second = left[c.Second] & Union(allowed, left[c.First], 0);
                    int first = left[c.First] & Union(allowed, second, _Count);
                    if (first == 0 || second == 0) return false;
                    changed |= first != left[c.First] || second != left[c.Second];
                    left[c.First] = first;
                    left[c.Second] = second;
                }
                int seen = 0;
                int twice = 0;
                for (int i = 0; i < _Count; i++)
                {
                    twice |= seen & left[i];
                    seen |= left[i];
                    if ((left[i] & (left[i] - 1)) != 0) continue;
                    for (int j = 0; j < _Count; j++)
                    {
                        if (j == i || (left[j] & left[i]) == 0) continue;
                        left[j] &= ~left[i];
                        if (left[j] == 0) return false;
                        changed = true;
                    }
                }
                if (seen != (1 << _Count) - 1) return false;
                // A square that only one thing can be on.
                for (int i = 0; i < _Count; i++)
                {
                    int only = left[i] & ~twice;
                    if (only == 0 || only == left[i]) continue;
                    if ((only & (only - 1)) != 0) return false;
                    left[i] = only;
                    changed = true;
                }
            }
            return true;
        }

        private static int Union(int[] allowed, int squares, int offset)
        {
            int ret = 0;
            for (; squares != 0; squares &= squares - 1) ret |= allowed[offset + BitOperations.TrailingZeroCount(squares)];
            return ret;
        }
    }
}

namespace Waffle.Generators.Reasoning.Repair
{
    using System;
    using System.Collections.Generic;
    using System.Linq;

    /// <summary>
    /// Finds every table that a damaged one can come from. Rows are numbers with their total at the end. A row whose total is
    /// right was shifted or not; a row whose total is wrong has a wrong number or exchanged one with another row.
    /// </summary>
    internal sealed class RepairSolver
    {
        private readonly List<int[]> _Rows;
        private readonly int[] _Sums;
        private readonly int _Shifted;
        private readonly int _Exchanged;
        private readonly int _Last;
        private readonly HashSet<string> _Found = new HashSet<string>(StringComparer.Ordinal);

        internal RepairSolver(IReadOnlyList<int[]> rows, int[] sums, int shifted, int exchanged)
        {
            ArgumentNullException.ThrowIfNull(rows);
            _Rows = rows.Select(r => (int[])r.Clone()).ToList();
            _Sums = Guard.NotNull(sums);
            _Shifted = Guard.AtLeastZero(shifted);
            _Exchanged = Guard.AtLeastZero(exchanged);
            _Last = sums.Length - 1;
        }

        // The number of different right tables, whatever the order of their rows.
        internal int Count()
        {
            _Found.Clear();
            Shift(0, _Shifted);
            return _Found.Count;
        }

        internal static int[] Unshifted(int[] row)
        {
            ArgumentNullException.ThrowIfNull(row);
            // The first number stood at the end, before the total.
            return row.Skip(1).Take(row.Length - 2).Append(row[0]).Append(row[^1]).ToArray();
        }

        private int Off(int row)
        {
            return _Rows[row][_Last] - _Rows[row].Take(_Last).Sum();
        }

        private void Shift(int from, int left)
        {
            if (left < 1)
            {
                Exchange(Enumerable.Range(0, _Rows.Count).Where(r => Off(r) != 0).ToList(), _Exchanged);
                return;
            }
            for (int r = from; r < _Rows.Count; r++)
            {
                if (Off(r) != 0) continue;
                int[] kept = _Rows[r];
                _Rows[r] = Unshifted(kept);
                Shift(r + 1, left - 1);
                _Rows[r] = kept;
            }
        }

        private void Exchange(List<int> wrong, int left)
        {
            if (left < 1)
            {
                Correct(wrong, 0);
                return;
            }
            for (int i = 0; i < wrong.Count; i++)
                for (int j = i + 1; j < wrong.Count; j++)
                    for (int c = 0; c < _Last; c++)
                    {
                        int a = wrong[i];
                        int b = wrong[j];
                        if (_Rows[b][c] - _Rows[a][c] != Off(a) || Off(a) != -Off(b)) continue;
                        Swap(a, b, c);
                        Exchange(wrong.Where(w => w != a && w != b).ToList(), left - 1);
                        Swap(a, b, c);
                    }
        }

        private void Swap(int a, int b, int column)
        {
            int kept = _Rows[a][column];
            _Rows[a][column] = _Rows[b][column];
            _Rows[b][column] = kept;
        }

        // Each row that is still wrong has one wrong number, the total included.
        private void Correct(List<int> wrong, int index)
        {
            if (index < wrong.Count)
            {
                int[] row = _Rows[wrong[index]];
                int off = Off(wrong[index]);
                for (int c = 0; c <= _Last; c++)
                {
                    int change = c == _Last ? -off : off;
                    row[c] += change;
                    Correct(wrong, index + 1);
                    row[c] -= change;
                }
                return;
            }
            for (int c = 0; c <= _Last; c++)
                if (_Rows.Sum(r => r[c]) != _Sums[c]) return;
            _Found.Add(String.Join("|", _Rows.Select(r => String.Join(",", r))));
        }
    }
}

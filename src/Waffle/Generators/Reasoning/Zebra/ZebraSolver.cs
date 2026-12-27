namespace Waffle.Generators.Reasoning.Zebra
{
    using System;
    using System.Collections.Generic;
    using System.Numerics;

    /// <summary>
    /// Counts the solutions of a house puzzle by a complete search: it only leaves out houses that a clue or the rule
    /// "one value of a kind per house" excludes, and tries every house that is left. Not thread safe.
    /// </summary>
    internal sealed class ZebraSolver
    {
        private readonly int _Houses;
        private readonly int _Values;
        private readonly IReadOnlyList<ZebraClue> _Clues;
        private int _StopAt;
        private int _Found;

        private ZebraSolver(int houses, int categories, IReadOnlyList<ZebraClue> clues)
        {
            _Houses = houses;
            _Values = houses * categories;
            _Clues = clues;
        }

        internal static int Count(int houses, int categories, IReadOnlyList<ZebraClue> clues, int stopAt)
        {
            ZebraSolver s = new ZebraSolver(houses, categories, clues) { _StopAt = stopAt };
            int[] open = new int[s._Values];
            Array.Fill(open, (1 << houses) - 1);
            s.Search(open);
            return s._Found;
        }

        private void Search(int[] open)
        {
            if (!Narrow(open)) return;
            int next = -1;
            for (int v = 0; v < _Values; v++)
                if (BitOperations.PopCount((uint)open[v]) > 1 && (next < 0 || BitOperations.PopCount((uint)open[v]) < BitOperations.PopCount((uint)open[next]))) next = v;
            if (next < 0)
            {
                _Found++;
                return;
            }
            for (int h = 0; h < _Houses && _Found < _StopAt; h++)
            {
                if ((open[next] & (1 << h)) == 0) continue;
                int[] copy = (int[])open.Clone();
                copy[next] = 1 << h;
                Search(copy);
            }
        }

        private bool Narrow(int[] open)
        {
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (ZebraClue c in _Clues)
                {
                    bool single = c.Kind == ZebraClueEnum.At || c.Kind == ZebraClueEnum.NotAt;
                    int a = 0;
                    int b = 0;
                    for (int i = 0; i < _Houses; i++)
                    {
                        if ((open[c.A] & (1 << i)) == 0) continue;
                        for (int j = 0; j < _Houses; j++)
                        {
                            if ((!single && (open[c.B] & (1 << j)) == 0) || !c.Holds(i, j)) continue;
                            a |= 1 << i;
                            b |= 1 << j;
                        }
                    }
                    if (a == 0) return false;
                    if (a != open[c.A]) { open[c.A] = a; changed = true; }
                    if (!single && b != open[c.B]) { open[c.B] = b; changed = true; }
                }
                for (int first = 0; first < _Values; first += _Houses)
                {
                    int all = 0;
                    for (int v = first; v < first + _Houses; v++)
                    {
                        all |= open[v];
                        if (BitOperations.PopCount((uint)open[v]) != 1) continue;
                        for (int w = first; w < first + _Houses; w++)
                        {
                            if (w == v || (open[w] & open[v]) == 0) continue;
                            open[w] &= ~open[v];
                            if (open[w] == 0) return false;
                            changed = true;
                        }
                    }
                    if (all != (1 << _Houses) - 1) return false;
                }
            }
            return true;
        }
    }
}

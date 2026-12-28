namespace Waffle.Generators.Reasoning.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;

    /// <summary>
    /// Counts the solutions of a grid puzzle. Every item has a set of people that can still have it; clues and the rule that no two
    /// people share an item make the sets smaller, and what is left is tried.
    /// </summary>
    internal sealed class GridSolver
    {
        private readonly int _People = 0;
        private readonly int _Items = 0;
        private readonly List<GridRule> _Rules;
        private int _Found = 0;
        private int _Stop = 0;
        private int _Tries = 0;

        private GridSolver(int people, int categories, List<GridRule> rules)
        {
            _People = people;
            _Items = people * categories;
            _Rules = rules;
        }

        // The most positions that are looked at. A puzzle that needs more to show that it has one solution gets more clues.
        private const int _Effort = 250;

        // The number of solutions, at most the given number, which is also the answer when there is too much to try.
        internal static int Count(int people, int categories, List<GridRule> rules, int stop)
        {
            GridSolver s = new GridSolver(people, categories, rules);
            s._Stop = stop;
            int all = (1 << people) - 1;
            s.Search(Enumerable.Range(0, s._Items).Select(i => i < people ? 1 << i : all).ToArray());
            return s._Tries > _Effort ? stop : s._Found;
        }

        private void Search(int[] sets)
        {
            if (++_Tries > _Effort || !Reduce(sets)) return;
            int next = -1;
            for (int i = 0; i < _Items; i++)
                if (!One(sets[i]) && (next < 0 || BitOperations.PopCount((uint)sets[i]) < BitOperations.PopCount((uint)sets[next]))) next = i;
            if (next < 0)
            {
                _Found++;
                return;
            }
            for (int p = 0; p < _People && _Found < _Stop && _Tries <= _Effort; p++)
            {
                if ((sets[next] & 1 << p) == 0) continue;
                int[] copy = (int[])sets.Clone();
                copy[next] = 1 << p;
                Search(copy);
            }
        }

        private bool Reduce(int[] sets)
        {
            while (true)
            {
                int before = Left(sets);
                for (int i = 0; i < _Items; i++)
                {
                    if (sets[i] == 0) return false;
                    if (!One(sets[i])) continue;
                    for (int k = i / _People * _People; k < (i / _People + 1) * _People; k++)
                        if (k != i) sets[k] &= ~sets[i];
                }
                // Someone for whom only one item of a category is left has it.
                for (int c = 0; c < _Items; c += _People)
                {
                    int once = 0;
                    int twice = 0;
                    for (int i = c; i < c + _People; i++)
                    {
                        twice |= once & sets[i];
                        once |= sets[i];
                    }
                    if (once != (1 << _People) - 1) return false;
                    once &= ~twice;
                    for (int i = c; i < c + _People && once != 0; i++)
                        if ((sets[i] & once) != 0) sets[i] &= once;
                }
                foreach (GridRule r in _Rules)
                {
                    bool? first = Known(sets, r.First);
                    if (r.Second == null)
                    {
                        if (first == false) return false;
                        Force(sets, r.First, true);
                        continue;
                    }
                    bool? second = Known(sets, r.Second);
                    if (r.Either)
                    {
                        if (first != null && first == second) return false;
                        if (first != null) Force(sets, r.Second, !first.Value);
                        else if (second != null) Force(sets, r.First, !second.Value);
                    }
                    else
                    {
                        if (first == true && second == false) return false;
                        if (first == true) Force(sets, r.Second, true);
                        else if (second == false) Force(sets, r.First, false);
                    }
                }
                int left = Left(sets);
                if (left < 0) return false;
                if (left == before) return true;
            }
        }

        // How many possibilities are left, or -1 when an item has none.
        private static int Left(int[] sets)
        {
            int ret = 0;
            foreach (int s in sets)
            {
                if (s == 0) return -1;
                ret += BitOperations.PopCount((uint)s);
            }
            return ret;
        }

        private static bool? Known(int[] sets, GridAtom a)
        {
            int x = sets[a.First];
            int y = sets[a.Second];
            if ((x & y) == 0) return !a.Same;
            return One(x) && x == y ? a.Same : null;
        }

        private static void Force(int[] sets, GridAtom a, bool holds)
        {
            if (a.Same == holds)
            {
                sets[a.First] &= sets[a.Second];
                sets[a.Second] = sets[a.First];
                return;
            }
            if (One(sets[a.First])) sets[a.Second] &= ~sets[a.First];
            if (One(sets[a.Second])) sets[a.First] &= ~sets[a.Second];
        }

        private static bool One(int set)
        {
            return set != 0 && (set & set - 1) == 0;
        }
    }
}

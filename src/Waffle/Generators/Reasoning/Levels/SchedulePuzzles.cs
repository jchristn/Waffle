namespace Waffle.Generators.Reasoning.Levels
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
    /// The levels 2 to 5 of reasoning.constraints.schedule: more tasks, hardly a free place, and so many constraints that only a few
    /// schedules meet all of them.
    /// </summary>
    internal static class SchedulePuzzles
    {
        private const int _Rooms = 2;
        private static readonly int[] _Tasks = new int[] { 6, 8, 10, 13 };
        // The most schedules that may be left.
        private static readonly int[] _Most = new int[] { 30, 10, 4, 2 };

        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int n = _Tasks[level - 2];
            int slots = (n + 1) / _Rooms;
            int most = _Most[level - 2];
            List<int> places = random.Shuffle(Enumerable.Range(0, slots * _Rooms).Select(i => i / _Rooms + 1));
            int[] slotOf = places.Take(n).ToArray();
            List<int[]> pool = new List<int[]>();
            for (int a = 0; a < n; a++)
            {
                for (int b = 0; b < n; b++)
                {
                    int gap = slotOf[b] - slotOf[a];
                    if (gap > 0) pool.Add(new int[] { 0, a, b, 0 });
                    if (gap > 1 && random.Next(4) == 0) pool.Add(new int[] { 2, a, b, gap });
                    if (a < b && gap != 0 && random.Next(2) == 0) pool.Add(new int[] { 1, a, b, 0 });
                }
                for (int s = 1; s <= slots; s++)
                    if (s != slotOf[a] && random.Next(3) == 0) pool.Add(new int[] { 3, a, s, 0 });
            }
            pool = random.Shuffle(pool);
            int count = n;
            while (Count(n, slots, pool.GetRange(0, count), most + 1) > most) count++;
            List<int[]> chosen = pool.GetRange(0, count);
            for (int i = chosen.Count - 1; i >= 0; i--)
            {
                int[] removed = chosen[i];
                chosen.RemoveAt(i);
                if (Count(n, slots, chosen, most + 1) > most) chosen.Insert(i, removed);
            }

            List<string> names = Enumerable.Range(0, n).Select(i => ((char)('A' + i)).ToString()).ToList();
            StringBuilder sb = new StringBuilder("Schedule ").Append(n).Append(" tasks (").Append(CaseKit.Series(names)).Append(") into time slots 1 to ").Append(slots).Append(". Each task takes exactly one slot. There are two rooms, so at most two tasks can share a slot.\n\nConstraints:\n");
            foreach (int[] c in chosen)
            {
                string a = names[c[1]];
                string text = c[0] == 0 ? "Task " + a + " must be in an earlier slot than task " + names[c[2]] + "."
                    : c[0] == 1 ? "Tasks " + a + " and " + names[c[2]] + " need the same person, so they cannot share a slot."
                    : c[0] == 2 ? "Task " + names[c[2]] + " must be exactly " + c[3] + " slots later than task " + a + "."
                    : "Task " + a + " cannot be in slot " + c[2] + ".";
                sb.Append("- ").Append(text).Append('\n');
            }
            sb.Append("\nGive one line per task in the form <task>: <slot>, for example A: 1. Any schedule that meets every constraint is accepted.");
            CaseInstance ret = CaseKit.Single(context, null, null, sb.ToString(), String.Join("\n", names.Select((t, i) => t + ": " + slotOf[i])));
            ret.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            ret.Parameters["tasks"] = CaseKit.I(n);
            ret.Parameters["constraints"] = CaseKit.I(chosen.Count);
            ret.Parameters["schedules"] = CaseKit.I(Count(n, slots, chosen, most + 1));
            CaseKit.Grader(ret, "checker", CaseKit.Checker("schedule", "scheduleValid", new Dictionary<string, string>
            {
                ["tasks"] = String.Join(",", names),
                ["slots"] = CaseKit.I(slots),
                ["capacity"] = CaseKit.I(_Rooms),
                ["before"] = String.Join(";", chosen.Where(c => c[0] == 0).Select(c => names[c[1]] + ">" + names[c[2]])),
                ["apart"] = String.Join(";", chosen.Where(c => c[0] == 1).Select(c => names[c[1]] + "|" + names[c[2]])),
                ["later"] = String.Join(";", chosen.Where(c => c[0] == 2).Select(c => names[c[1]] + ">" + names[c[2]] + ">" + c[3])),
                ["never"] = String.Join(";", chosen.Where(c => c[0] == 3).Select(c => names[c[1]] + "|" + c[2]))
            }));
            return ret;
        }

        // The number of schedules, at most the given number.
        internal static int Count(int tasks, int slots, List<int[]> constraints, int stop)
        {
            int all = (1 << slots + 1) - 2;
            int[] sets = Enumerable.Repeat(all, tasks).ToArray();
            foreach (int[] c in constraints.Where(c => c[0] == 3)) sets[c[1]] &= ~(1 << c[2]);
            return Search(sets, new int[slots + 1], new bool[tasks], constraints.Where(c => c[0] != 3).ToList(), stop);
        }

        private static int Search(int[] sets, int[] used, bool[] done, List<int[]> pairs, int stop)
        {
            int next = -1;
            for (int i = 0; i < sets.Length; i++)
                if (!done[i] && (next < 0 || Bits(sets[i]) < Bits(sets[next]))) next = i;
            if (next < 0) return 1;
            int found = 0;
            done[next] = true;
            for (int s = 1; s < used.Length && found < stop; s++)
            {
                if ((sets[next] & 1 << s) == 0 || used[s] >= _Rooms) continue;
                int[] left = (int[])sets.Clone();
                left[next] = 1 << s;
                foreach (int[] p in pairs)
                {
                    if (p[1] != next && p[2] != next) continue;
                    bool first = p[1] == next;
                    int other = first ? p[2] : p[1];
                    int allowed = p[0] == 1 ? ~(1 << s) : p[0] == 2 ? Bit(first ? s + p[3] : s - p[3]) : first ? ~((1 << s + 1) - 1) : (1 << s) - 1;
                    left[other] &= allowed;
                }
                used[s]++;
                if (used[s] == _Rooms)
                    for (int i = 0; i < left.Length; i++) if (!done[i]) left[i] &= ~(1 << s);
                if (left.All(x => x != 0)) found += Search(left, used, done, pairs, stop - found);
                used[s]--;
            }
            done[next] = false;
            return found;
        }

        private static int Bit(int slot)
        {
            return slot < 1 || slot > 30 ? 0 : 1 << slot;
        }

        private static int Bits(int set)
        {
            return System.Numerics.BitOperations.PopCount((uint)set);
        }
    }
}

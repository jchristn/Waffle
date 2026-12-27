namespace Waffle.Generators.Code.Patch
{
    using System;
    using System.Collections.Generic;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Hashing;

    /// <summary>
    /// The functions code.patch and code.patch.none draw from. Thread safe (immutable).
    /// </summary>
    public static class PatchShapes
    {
        /// <summary>
        /// Every shape.
        /// </summary>
        public static readonly IReadOnlyList<PatchShape> All = new List<PatchShape>
        {
            new PatchShape("streak", "longest_streak longest_stretch best_streak",
                "the length of the longest run of neighbouring values that are all `limit` or more, and 0 when no value is", """
                def NAME(values, limit):
                    best = 0
                    run = 0
                    for v in values:
                        if v >= limit:
                            run += 1
                        else:
                            run = 0
                        if run > best:
                            best = run
                    return best
                """, r => Input(r, 6, 9, 1, 12, r.Range(4, 8)),
                Edit(2, "best = 1"), Edit(3, "run = 1"), Edit(5, "if v > limit:"), Edit(5, "if v >= limit - 1:"), Edit(6, "run += 2"), Edit(8, "run = 1"), Edit(8, "run = run - 1"), Edit(9, "if run > best + 1:"), Edit(9, "if run >= best:"), Edit(10, "best = best + 1"), Edit(11, "return best + 1"), Edit(11, "return run")),
            new PatchShape("steps", "count_jumps count_rises steep_steps",
                "how many values are greater than the value just before them by `step` or more", """
                def NAME(values, step):
                    count = 0
                    for i in range(1, len(values)):
                        gap = values[i] - values[i - 1]
                        if gap >= step:
                            count += 1
                    return count
                """, r => Input(r, 6, 9, 1, 15, r.Range(2, 5)),
                Edit(2, "count = 1"), Edit(3, "for i in range(2, len(values)):"), Edit(3, "for i in range(1, len(values) - 1):"), Edit(4, "gap = values[i] - values[0]"), Edit(4, "gap = values[i - 1] - values[i]"), Edit(4, "gap = abs(values[i] - values[i - 1])"), Edit(5, "if gap > step:"), Edit(5, "if gap >= step - 1:"), Edit(5, "if gap >= 1:"), Edit(6, "count += gap"), Edit(6, "count = 1"), Edit(7, "return count + 1")),
            new PatchShape("tank", "spilled_total overflow_total lost_water",
                "how much is spilled in total by a tank that starts empty and holds at most `size`: each value is poured in, whatever does not fit is spilled, and then 3 units drain away, or all that is left when it is less", """
                def NAME(values, size):
                    level = 0
                    spilled = 0
                    for v in values:
                        level += v
                        if level > size:
                            spilled += level - size
                            level = size
                        level = max(level - 3, 0)
                    return spilled
                """, r => Input(r, 5, 8, 1, 12, r.Range(8, 15)),
                Edit(2, "level = 3"), Edit(3, "spilled = 1"), Edit(5, "level = v"), Edit(6, "if level >= size:"), Edit(6, "if level > size + 1:"), Edit(7, "spilled = level - size"), Edit(7, "spilled += v"), Edit(7, "spilled += level - size + 1"), Edit(8, "level = 0"), Edit(8, "level = size - 3"), Edit(9, "level = max(level - 3, 3)"), Edit(9, "level = level - 3"), Edit(9, "level = max(level - 4, 0)"), Edit(9, "level = max(level - 3, 1)"), Edit(6, "if level > size and v > 3:"), Edit(7, "spilled += min(level - size, 6)"), Edit(10, "return spilled + level")),
            new PatchShape("runnerUp", "runner_up second_best next_highest",
                "the second highest of the different values that are `top` or less, and 0 when there are fewer than two such values", """
                def NAME(values, top):
                    first = 0
                    second = 0
                    for v in values:
                        if v <= top:
                            if v > first:
                                second = first
                                first = v
                            else:
                                if v < first and v > second:
                                    second = v
                    return second
                """, r => Input(r, 6, 9, 1, 20, r.Range(12, 19)),
                Edit(2, "first = 1"), Edit(3, "second = 1"), Edit(5, "if v < top:"), Edit(5, "if v <= top + 1:"), Edit(6, "if v >= first:"), Edit(7, "second = v"), Edit(7, "second = max(second, 1)"), Edit(8, "first = max(first, second)"), Edit(10, "if v <= first and v > second:"), Edit(10, "if v < first and v > second + 1:"), Edit(10, "if v < first:"), Edit(11, "second = second + 1"), Edit(12, "return first")),
            new PatchShape("blocks", "billed_units rounded_total units_to_pay",
                "the sum of the values after each one is rounded up to a multiple of `block`", """
                def NAME(values, block):
                    total = 0
                    for v in values:
                        blocks = v // block
                        if v % block > 0:
                            blocks += 1
                        total += blocks * block
                    return total
                """, r => Input(r, 4, 6, 1, 30, r.Range(5, 9)),
                Edit(2, "total = block"), Edit(4, "blocks = v // block + 1"), Edit(4, "blocks = max(v // block, 1)"), Edit(5, "if v % block > 1:"), Edit(5, "if v % block >= 0:"), Edit(5, "if v > block:"), Edit(5, "if v % block > 2:"), Edit(5, "if v % block > 0 and v > 2:"), Edit(5, "if v % block > 0 and total > 0:"), Edit(5, "if v % block != 1:"), Edit(6, "blocks += 2"), Edit(6, "blocks = 1"), Edit(7, "total += blocks * block + v % block"), Edit(7, "total += max(v, block)"), Edit(7, "total = blocks * block"), Edit(8, "return total - block"), Edit(8, "return total // block")),
            new PatchShape("reach", "reached_at days_to_goal goal_position",
                "the position, counted from 1, of the first value at which the sum of all values so far is `goal` or more, and 0 when the sum never gets there", """
                def NAME(values, goal):
                    total = 0
                    for i in range(len(values)):
                        total += values[i]
                        if total >= goal:
                            return i + 1
                    return 0
                """, r => Input(r, 5, 8, 1, 10, r.Range(12, 38)),
                Edit(2, "total = 1"), Edit(3, "for i in range(1, len(values)):"), Edit(3, "for i in range(len(values) - 1):"), Edit(4, "total = values[i]"), Edit(4, "total += values[0]"), Edit(4, "total += max(values[i], 2)"), Edit(5, "if total > goal:"), Edit(5, "if total >= goal + 1:"), Edit(5, "if total + 1 >= goal:"), Edit(6, "return i"), Edit(6, "return max(i, 1)"), Edit(6, "return i + 2"), Edit(7, "return 1"), Edit(7, "return len(values)")),
            new PatchShape("walk", "capped_changes total_change movement_sum",
                "the sum of the differences between neighbouring values, each taken without its sign and counted as `cap` at most", """
                def NAME(values, cap):
                    total = 0
                    for i in range(len(values) - 1):
                        gap = abs(values[i] - values[i + 1])
                        if gap > cap:
                            gap = cap
                        total += gap
                    return total
                """, r => Input(r, 4, 7, 1, 20, r.Range(9, 14)),
                Edit(2, "total = 1"), Edit(3, "for i in range(1, len(values) - 1):"), Edit(3, "for i in range(len(values) - 2):"), Edit(4, "gap = max(values[i] - values[i + 1], 0)"), Edit(4, "gap = abs(values[0] - values[i + 1])"), Edit(5, "if gap >= cap:"), Edit(5, "if gap > cap + 1:"), Edit(5, "if gap > cap + 2:"), Edit(5, "if gap > cap and i > 0:"), Edit(5, "if total + gap > cap * 3:"), Edit(6, "gap = 0"), Edit(6, "gap = cap + 1"), Edit(6, "gap = gap - cap"), Edit(6, "gap = gap - 1"), Edit(7, "total += min(gap, cap - 1)"), Edit(8, "return max(total, cap)")),
            new PatchShape("repeats", "repeated_values frequent_values common_values",
                "how many different values occur `times` times or more in the list", """
                def NAME(values, times):
                    count = 0
                    for i in range(len(values)):
                        same = 0
                        earlier = 0
                        for k in range(len(values)):
                            if values[k] == values[i]:
                                same += 1
                                if k < i:
                                    earlier += 1
                        if earlier == 0 and same >= times:
                            count += 1
                    return count
                """, r => Input(r, 7, 10, 1, 5, r.Range(2, 3)),
                Edit(2, "count = 1"), Edit(3, "for i in range(1, len(values)):"), Edit(4, "same = 1"), Edit(5, "earlier = 1"), Edit(6, "for k in range(1, len(values)):"), Edit(6, "for k in range(i, len(values)):"), Edit(8, "same += i"), Edit(9, "if k <= i:"), Edit(9, "if k > i:"), Edit(9, "if k < i and k > 0:"), Edit(11, "if earlier < 2 and same >= times:"), Edit(11, "if same >= times:"), Edit(11, "if earlier == 0 and same > times:"), Edit(11, "if earlier == 0 and same == times:"), Edit(11, "if earlier == 1 and same >= times:"), Edit(12, "count += same"), Edit(13, "return max(count, 1)"))
        };

        private static SketchEdit Edit(int line, string text)
        {
            return new SketchEdit(line, text);
        }

        private static CodeInput Input(SeededRandom random, int minLength, int maxLength, int min, int max, int argument)
        {
            CodeInput input = new CodeInput { Argument = argument };
            int length = random.Range(minLength, maxLength);
            for (int i = 0; i < length; i++) input.Values.Add(random.Range(min, max));
            return input;
        }
    }
}

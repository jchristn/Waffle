namespace Waffle.Generators.Code.Functions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Hashing;

    /// <summary>
    /// The families of levels 3 and 4: best choices, shortest ways with a state, a simulation, and counting with
    /// conditions.
    /// </summary>
    internal static class SearchTasks
    {
        internal static FunctionTask Build(SeededRandom random, int level, int family)
        {
            if (level == 3) return family == 0 ? Bookings(random) : family == 1 ? Maze(random) : Chain(random);
            return family == 0 ? Workers(random) : family == 1 ? Crates(random) : Formula(random);
        }

        private static List<List<int>> Rows(JsonNode? node)
        {
            return ((JsonArray)node!).Select(r => ((JsonArray)r!).Select(n => (int)n!).ToList()).ToList();
        }

        private static JsonArray List(IEnumerable<int> numbers)
        {
            return new JsonArray(numbers.Select(n => (JsonNode)n).ToArray());
        }

        private static FunctionTask Bookings(SeededRandom random)
        {
            int rest = random.Range(1, 3);
            int fee = random.Range(2, 5);
            string statement = SimpleTasks.Fill("offers is a list of [start, end, value] with whole numbers and start < end. Choose any of the offers, also none, so that after the end of a chosen offer at least |A| time units pass before the next chosen one starts. The result of a choice is the sum of its values minus |B| for every chosen offer after the first. Return the best possible result, which is at least 0.", rest, fee);
            string solution = SimpleTasks.Fill("def best_choice(offers):\n    offers = sorted(offers, key=lambda o: o[1])\n    best = []\n    for i in range(len(offers)):\n        start, end, value = offers[i]\n        total = value\n        for j in range(i):\n            if offers[j][1] + |A| <= start:\n                total = max(total, best[j] + value - |B|)\n        best.append(total)\n    return max(best + [0])", rest, fee);
            return new FunctionTask("best_choice", "offers", statement, solution, new string[] { "[1] + " + rest + " <= start", "[1] <= start", " - " + fee, "", "max(best + [0])", "best[-1] if best else 0" },
                i => new JsonArray(new JsonArray(Enumerable.Range(0, i < 2 ? i : Math.Min(11, 2 + i / 2)).Select(x =>
                {
                    int start = random.Range(0, 8 + 2 * i);
                    return (JsonNode)List(new int[] { start, start + random.Range(1, 6), random.Range(1, 15) });
                }).ToArray())),
                a =>
                {
                    List<List<int>> offers = Rows(a[0]);
                    int best = 0;
                    for (int chosen = 1; chosen < 1 << offers.Count; chosen++)
                    {
                        List<List<int>> picked = offers.Where((o, i) => (chosen & (1 << i)) != 0).OrderBy(o => o[0]).ToList();
                        if (Enumerable.Range(1, picked.Count - 1).All(i => picked[i][0] >= picked[i - 1][1] + rest)) best = Math.Max(best, picked.Sum(o => o[2]) - fee * (picked.Count - 1));
                    }
                    return best;
                });
        }

        private static FunctionTask Maze(SeededRandom random)
        {
            int mud = random.Range(3, 5);
            string statement = SimpleTasks.Fill("grid is a list of texts of equal length, a map seen from above. '.' is a free field, '#' a wall, '~' mud, 'k' a key and 'D' a door. You start at the top left field and want to reach the bottom right field; both are free. A step goes to a field directly above, below, left or right and costs 1, or |A| when the field you step on is mud. A door can be entered only after you have stepped on a field with a key; one key opens all doors and is never used up. Return the lowest total cost, or -1 when the goal cannot be reached.", mud);
            string solution = SimpleTasks.Fill("def cheapest(grid):\n    rows = len(grid)\n    cols = len(grid[0])\n    best = {(0, 0, False): 0}\n    todo = [(0, 0, False)]\n    while todo:\n        r, c, key = todo.pop(0)\n        cost = best[(r, c, key)]\n        for dr, dc in [(0, 1), (1, 0), (0, -1), (-1, 0)]:\n            y = r + dr\n            x = c + dc\n            if y < 0 or x < 0 or y >= rows or x >= cols:\n                continue\n            field = grid[y][x]\n            if field == '#' or (field == 'D' and not key):\n                continue\n            state = (y, x, key or field == 'k')\n            total = cost + (|A| if field == '~' else 1)\n            if state not in best or total < best[state]:\n                best[state] = total\n                todo.append(state)\n    ends = [best[(rows - 1, cols - 1, k)] for k in [False, True] if (rows - 1, cols - 1, k) in best]\n    return min(ends) if ends else -1", mud);
            return new FunctionTask("cheapest", "grid", statement, solution, new string[] { " or (field == 'D' and not key)", "", " or total < best[state]", "", "field == 'D' and not key", "field == 'D'" },
                i =>
                {
                    int height = i < 2 ? 1 : 3 + i / 5;
                    int width = i < 2 ? 1 + i * 2 : 3 + i / 4;
                    char[][] g = Enumerable.Range(0, height).Select(r => Enumerable.Range(0, width).Select(c => ".....###~~D"[random.Next(11)]).ToArray()).ToArray();
                    if (i > 1) g[random.Next(height)][random.Next(width)] = 'k';
                    g[0][0] = '.';
                    g[height - 1][width - 1] = '.';
                    return new JsonArray(new JsonArray(g.Select(r => (JsonNode)new string(r)).ToArray()));
                },
                a => Cheapest(((JsonArray)a[0]!).Select(r => (string)r!).ToList(), mud));
        }

        // Costs are improved over all fields until nothing changes.
        private static int Cheapest(List<string> grid, int mud)
        {
            int width = grid[0].Length;
            int fields = grid.Count * width;
            const int none = 1000000;
            int[] cost = Enumerable.Repeat(none, 2 * fields).ToArray();
            cost[0] = 0;
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int s = 0; s < 2 * fields; s++)
                {
                    if (cost[s] == none) continue;
                    int at = s % fields;
                    for (int to = 0; to < fields; to++)
                    {
                        if (Math.Abs(to / width - at / width) + Math.Abs(to % width - at % width) != 1) continue;
                        char f = grid[to / width][to % width];
                        if (f == '#' || (f == 'D' && s < fields)) continue;
                        int state = to + (s >= fields || f == 'k' ? fields : 0);
                        int total = cost[s] + (f == '~' ? mud : 1);
                        if (total >= cost[state]) continue;
                        cost[state] = total;
                        changed = true;
                    }
                }
            }
            int best = Math.Min(cost[fields - 1], cost[2 * fields - 1]);
            return best == none ? -1 : best;
        }

        private static FunctionTask Chain(SeededRandom random)
        {
            int low = random.Range(1, 2);
            int high = low + random.Range(2, 4);
            string statement = SimpleTasks.Fill("numbers is a list of whole numbers. Choose some of them without changing their order. For every two chosen numbers that follow each other in your choice, the difference between them, in either direction, must be at least |A| and at most |B|, and rises and falls must take turns: after a step up comes a step down, and after a step down a step up. Return the largest possible number of chosen numbers.", low, high);
            string solution = SimpleTasks.Fill("def zigzag(numbers):\n    up = []\n    down = []\n    for i, n in enumerate(numbers):\n        u = 1\n        d = 1\n        for j in range(i):\n            step = n - numbers[j]\n            if |A| <= step <= |B|:\n                u = max(u, down[j] + 1)\n            if |A| <= -step <= |B|:\n                d = max(d, up[j] + 1)\n        up.append(u)\n        down.append(d)\n    return max(up + down + [0])", low, high);
            return new FunctionTask("zigzag", "numbers", statement, solution, new string[] { " <= step <= " + high, " <= step", "u = max(u, down[j] + 1)", "u = max(u, up[j] + 1)", "max(up + down + [0])", "max(up + [0])" },
                i => new JsonArray(List(Enumerable.Range(0, Math.Min(11, i)).Select(x => random.Range(1, 12)))),
                a =>
                {
                    List<int> numbers = ((JsonArray)a[0]!).Select(n => (int)n!).ToList();
                    int best = 0;
                    for (int chosen = 1; chosen < 1 << numbers.Count; chosen++)
                    {
                        List<int> picked = numbers.Where((n, i) => (chosen & (1 << i)) != 0).ToList();
                        List<int> steps = picked.Skip(1).Select((n, i) => n - picked[i]).ToList();
                        if (steps.All(s => Math.Abs(s) >= low && Math.Abs(s) <= high) && steps.Skip(1).Select((s, i) => s * steps[i]).All(p => p < 0)) best = Math.Max(best, picked.Count);
                    }
                    return best;
                });
        }

        private static FunctionTask Workers(SeededRandom random)
        {
            int age = random.Range(2, 4);
            string statement = SimpleTasks.Fill("jobs is a list of [duration, priority, needs]. duration and priority are whole numbers of at least 1, and needs is a list of the positions (from 0) of jobs that must be finished first; a job only needs jobs that come before it in the list. Two workers start at time 0. Whenever a worker is free, it takes a job that is ready and not taken: all its needed jobs have finished at that time or earlier. Among several ready jobs the one with the highest score is taken, where the score is the priority plus one for every |A| full time units since the job became ready (a job without needs is ready at time 0, any other when the last job it needs finishes). With equal scores, the job that comes first in the list is taken. If both workers are free, one takes a job first and then the other. Return the list of the finish times of all jobs, in the order of the list.", age);
            string solution = SimpleTasks.Fill("def finish_times(jobs):\n    done = {}\n    time = 0\n    while len(done) < len(jobs):\n        while len([j for j in done if done[j] > time]) < 2:\n            best = None\n            for i, (duration, priority, needs) in enumerate(jobs):\n                if i in done or not all(n in done and done[n] <= time for n in needs):\n                    continue\n                ready = max([done[n] for n in needs] + [0])\n                score = priority + (time - ready) // |A|\n                if best is None or score > best[0]:\n                    best = (score, i)\n            if best is None:\n                break\n            done[best[1]] = time + jobs[best[1]][0]\n        time += 1\n    return [done[i] for i in range(len(jobs))]", age);
            return new FunctionTask("finish_times", "jobs", statement, solution, new string[] { " + (time - ready) // " + age, "", "score > best[0]", "score >= best[0]", "(time - ready)", "time" },
                i => new JsonArray(new JsonArray(Enumerable.Range(0, i < 2 ? i : 3 + i / 2).Select(x => (JsonNode)new JsonArray(random.Range(1, 7), random.Range(1, 4), List(Enumerable.Range(0, x).Where(n => random.Next(5) == 0)))).ToArray())),
                a => FinishTimes((JsonArray)a[0]!, age));
        }

        // From event to event: the time jumps to the next finish of a worker.
        private static JsonNode FinishTimes(JsonArray jobs, int age)
        {
            int[] finish = Enumerable.Repeat(-1, jobs.Count).ToArray();
            int[] free = new int[] { 0, 0 };
            while (finish.Any(f => f < 0))
            {
                int worker = free[0] <= free[1] ? 0 : 1;
                int now = free[worker];
                int best = -1;
                int score = 0;
                for (int i = 0; i < jobs.Count; i++)
                {
                    List<int> needs = ((JsonArray)jobs[i]![2]!).Select(n => finish[(int)n!]).ToList();
                    if (finish[i] >= 0 || needs.Any(f => f < 0 || f > now)) continue;
                    int s = (int)jobs[i]![1]! + (now - needs.Append(0).Max()) / age;
                    if (best >= 0 && s <= score) continue;
                    best = i;
                    score = s;
                }
                if (best < 0) free[worker] = free[1 - worker] > now ? free[1 - worker] : now + 1;
                else free[worker] = finish[best] = now + (int)jobs[best]![0]!;
            }
            return List(finish);
        }

        private static FunctionTask Crates(SeededRandom random)
        {
            int most = random.Range(2, 3);
            string statement = SimpleTasks.Fill("weights is a list of whole numbers of at least 1, limit is a whole number that is at least as large as every weight, and apart is a list of pairs [i, j] of different positions in weights. Put all things into crates. The weights in one crate add up to at most limit, a crate holds at most |A| things, and the two things of a pair in apart must not be in the same crate. Return the smallest possible number of crates.", most);
            string solution = SimpleTasks.Fill("def fewest_crates(weights, limit, apart):\n    n = len(weights)\n    best = [n]\n    crates = []\n\n    def fits(i, crate):\n        if len(crate) >= |A| or sum(weights[k] for k in crate) + weights[i] > limit:\n            return False\n        return not any([i, k] in apart or [k, i] in apart for k in crate)\n\n    def place(i):\n        if len(crates) >= best[0]:\n            return\n        if i == n:\n            best[0] = len(crates)\n            return\n        for crate in crates:\n            if fits(i, crate):\n                crate.append(i)\n                place(i + 1)\n                crate.pop()\n        crates.append([i])\n        place(i + 1)\n        crates.pop()\n\n    place(0)\n    return best[0]", most);
            return new FunctionTask("fewest_crates", "weights, limit, apart", statement, solution, new string[] { "len(crate) >= " + most, "len(crate) > " + most, " or [k, i] in apart", "", "                place(i + 1)\n                crate.pop()", "                place(i + 1)\n                crate.pop()\n                return" },
                i =>
                {
                    int count = i < 2 ? i : Math.Min(8, 3 + i / 2);
                    List<int> weights = Enumerable.Range(0, count).Select(x => random.Range(1, i % 2 == 0 ? 4 : 9)).ToList();
                    JsonArray apart = new JsonArray();
                    for (int k = 0; count > 1 && k < count - 1; k++)
                    {
                        List<int> two = random.Sample(Enumerable.Range(0, count).ToList(), 2);
                        apart.Add((JsonNode)List(two));
                    }
                    return new JsonArray(List(weights), random.Range(10, 15), apart);
                },
                a => Fewest(((JsonArray)a[0]!).Select(w => (int)w!).ToList(), (int)a[1]!, Rows(a[2]), most));
        }

        // Over the sets of things: the crates for a set are one more than for what is left after one good crate.
        private static int Fewest(List<int> weights, int limit, List<List<int>> apart, int most)
        {
            int all = 1 << weights.Count;
            bool[] good = Enumerable.Range(0, all).Select(s =>
            {
                List<int> held = Enumerable.Range(0, weights.Count).Where(i => (s & (1 << i)) != 0).ToList();
                return held.Count <= most && held.Sum(i => weights[i]) <= limit && !apart.Any(p => held.Contains(p[0]) && held.Contains(p[1]));
            }).ToArray();
            int[] fewest = new int[all];
            for (int s = 1; s < all; s++)
            {
                fewest[s] = weights.Count;
                for (int part = s; part > 0; part = (part - 1) & s)
                    if (good[part]) fewest[s] = Math.Min(fewest[s], fewest[s & ~part] + 1);
            }
            return fewest[all - 1];
        }

        private static FunctionTask Formula(SeededRandom random)
        {
            // Unusual rules: + before *, and - from right to left, last of all.
            bool plusFirst = random.Next(3) > 0;
            string tight = plusFirst ? "+" : "*";
            string loose = plusFirst ? "*" : "+";
            string statement = "text is a formula of whole numbers, the signs + - * and round brackets, without spaces, for example 7-2*(3+1). It follows unusual rules. What is in brackets is worked out first. Then " + tight + " comes before " + loose + ", and - comes last. Several - in a row are worked out from right to left, so 9-4-1 is 9-(4-1). There is no sign in front of a number. Return the value of the formula.";
            string work = "            if sign == '+':\n                value = value + right\n            else:\n                value = value * right\n";
            string solution = "def formula(text):\n    at = [0]\n\n    def atom():\n        if text[at[0]] == '(':\n            at[0] += 1\n            value = last()\n            at[0] += 1\n            return value\n        start = at[0]\n        while at[0] < len(text) and text[at[0]].isdigit():\n            at[0] += 1\n        return int(text[start:at[0]])\n\n    def row(sign, part):\n        value = part()\n        while at[0] < len(text) and text[at[0]] == sign:\n            at[0] += 1\n            right = part()\n" + work + "        return value\n\n    def tight():\n        return row('" + tight + "', atom)\n\n    def loose():\n        return row('" + loose + "', tight)\n\n    def last():\n        value = loose()\n        if at[0] < len(text) and text[at[0]] == '-':\n            at[0] += 1\n            return value - last()\n        return value\n\n    return last()";
            return new FunctionTask("formula", "text", statement, solution, new string[] { "return value - last()", "value = value - loose()\n            while at[0] < len(text) and text[at[0]] == '-':\n                at[0] += 1\n                value = value - loose()", "row('" + tight + "', atom)", "row('" + loose + "', atom)" , "row('" + loose + "', tight)", "row('" + loose + "', atom)" },
                i => new JsonArray(i == 0 ? random.Range(1, 99).ToString(System.Globalization.CultureInfo.InvariantCulture) : Written(random, i < 3 ? 0 : 2, Math.Min(5, 1 + i / 2))),
                a => Value((string)a[0]!, tight[0], loose[0]));
        }

        private static string Written(SeededRandom random, int depth, int parts)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < parts; i++)
            {
                if (i > 0) sb.Append("+-*-"[random.Next(4)]);
                if (depth > 0 && random.Next(4) == 0) sb.Append('(').Append(Written(random, depth - 1, 3)).Append(')');
                else sb.Append(random.Range(1, 12));
            }
            return sb.ToString();
        }

        // Splits at the sign that is worked out last: the first - outside brackets, else the last loose or tight sign.
        private static long Value(string text, char tight, char loose)
        {
            foreach (char sign in new char[] { '-', loose, tight })
            {
                int depth = 0;
                int found = -1;
                for (int i = 0; i < text.Length; i++)
                {
                    depth += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
                    if (depth == 0 && text[i] == sign && (found < 0 || sign != '-')) found = i;
                }
                if (found < 0) continue;
                long left = Value(text.Substring(0, found), tight, loose);
                long right = Value(text.Substring(found + 1), tight, loose);
                return sign == '-' ? left - right : sign == '+' ? left + right : left * right;
            }
            return text[0] == '(' ? Value(text.Substring(1, text.Length - 2), tight, loose) : Int64.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

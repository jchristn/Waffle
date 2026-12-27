namespace Waffle.Generators.Code.Functions
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.Json.Nodes;
    using Waffle.Hashing;

    /// <summary>
    /// The families of levels 1 and 2: one pass over a list or text, and ranges, nested texts and rankings.
    /// </summary>
    internal static class SimpleTasks
    {
        internal static FunctionTask Build(SeededRandom random, int level, int family)
        {
            if (level == 1) return family == 0 ? Climb(random) : family == 1 ? Runs(random) : Meter(random);
            return family == 0 ? Merge(random) : family == 1 ? Unfold(random) : Ranking(random);
        }

        internal static string Fill(string text, params int[] numbers)
        {
            for (int i = 0; i < numbers.Length; i++) text = text.Replace("|" + "ABCD"[i] + "|", numbers[i].ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal);
            return text;
        }

        private static string Letters(SeededRandom random, string alphabet, int length)
        {
            return String.Concat(Enumerable.Range(0, length).Select(i => alphabet[random.Next(alphabet.Length)]));
        }

        private static List<int> Numbers(JsonNode? node)
        {
            return ((JsonArray)node!).Select(n => (int)n!).ToList();
        }

        private static JsonArray List(IEnumerable<int> numbers)
        {
            return new JsonArray(numbers.Select(n => (JsonNode)n).ToArray());
        }

        private static FunctionTask Climb(SeededRandom random)
        {
            int k = random.Range(3, 5);
            int add = random.Range(2, 6);
            string statement = Fill("numbers is a list of whole numbers. Go through it from left to right and keep a number when it is larger than the last number that was kept. The first number is always kept. A number that is a multiple of |A| is never kept, not even as the first one; instead, the last kept number, if there is one, is replaced by itself plus |B|. The new value takes its place in the list of kept numbers, and later numbers are compared with it. Return the list of kept numbers.", k, add);
            string solution = Fill("def climb(numbers):\n    kept = []\n    for n in numbers:\n        if n % |A| == 0:\n            if kept:\n                kept[-1] += |B|\n        elif not kept or n > kept[-1]:\n            kept.append(n)\n    return kept", k, add);
            return new FunctionTask("climb", "numbers", statement, solution, new string[] { "n > kept[-1]", "n >= kept[-1]", "            if kept:\n                kept[-1] += " + add, "            pass", "    return kept", "    return [n for n in kept if n in numbers]" },
                i => new JsonArray(List(Enumerable.Range(0, i < 3 ? i : 3 + i / 2).Select(x => random.Range(1, 9 + 2 * x)))),
                a =>
                {
                    Stack<int> kept = new Stack<int>();
                    foreach (int n in Numbers(a[0]))
                    {
                        if (n % k != 0)
                        {
                            if (kept.Count == 0 || kept.Peek() < n) kept.Push(n);
                        }
                        else if (kept.Count > 0) kept.Push(kept.Pop() + add);
                    }
                    return List(kept.Reverse());
                });
        }

        private static FunctionTask Runs(SeededRandom random)
        {
            int k = random.Range(2, 3);
            string statement = Fill("text consists of small letters. A run is a longest stretch of equal letters that stand next to each other. Replace every run of at least |A| letters by its length followed by the letter, and write every shorter run as capital letters. When two replaced runs follow each other directly, put a hyphen between them. Return the new text.", k);
            string solution = Fill("def pack(text):\n    out = ''\n    packed = False\n    i = 0\n    while i < len(text):\n        j = i\n        while j < len(text) and text[j] == text[i]:\n            j += 1\n        if j - i >= |A|:\n            if packed:\n                out += '-'\n            out += str(j - i) + text[i]\n            packed = True\n        else:\n            out += text[i:j].upper()\n            packed = False\n        i = j\n    return out", k);
            return new FunctionTask("pack", "text", statement, solution, new string[] { "j - i >= ", "j - i > ", "            packed = False\n", "", ".upper()", "" },
                i => new JsonArray(String.Concat(Enumerable.Range(0, i < 3 ? i : 3 + i / 3).Select(x => new string("abcd"[random.Next(4)], random.Pick(new int[] { 1, 1, 2, 3, 4, 11 }))))),
                a =>
                {
                    string text = (string)a[0]!;
                    List<string> runs = new List<string>();
                    foreach (char c in text)
                    {
                        if (runs.Count > 0 && runs[^1][0] == c) runs[^1] += c;
                        else runs.Add(c.ToString());
                    }
                    StringBuilder sb = new StringBuilder();
                    for (int i = 0; i < runs.Count; i++)
                    {
                        if (runs[i].Length < k) sb.Append(runs[i].ToUpperInvariant());
                        else sb.Append(i > 0 && runs[i - 1].Length >= k ? "-" : "").Append(runs[i].Length).Append(runs[i][0]);
                    }
                    return sb.ToString();
                });
        }

        private static FunctionTask Meter(SeededRandom random)
        {
            int up = random.Range(2, 5);
            int down = random.Range(3, 7);
            string statement = Fill("text consists of small letters. A meter starts at 0. For every vowel (a, e, i, o, u) it rises by |A|. For every letter that equals the letter directly before it, it falls by |B|; a vowel that repeats does both, first the rise and then the fall. After each letter, a meter below 0 is set to 0. Return the highest value that the meter had after any letter, or 0 for an empty text.", up, down);
            string solution = Fill("def meter(text):\n    value = 0\n    best = 0\n    before = ''\n    for c in text:\n        if c in 'aeiou':\n            value += |A|\n        if c == before:\n            value -= |B|\n        value = max(value, 0)\n        best = max(best, value)\n        before = c\n    return best", up, down);
            return new FunctionTask("meter", "text", statement, solution, new string[] { "        value = max(value, 0)\n", "", "        if c == before", "        elif c == before", "return best", "return value" },
                i => new JsonArray(Letters(random, "aabbeeooiklst", i < 2 ? i : 4 + 2 * i)),
                a =>
                {
                    string text = (string)a[0]!;
                    int value = 0;
                    List<int> seen = new List<int> { 0 };
                    for (int i = 0; i < text.Length; i++)
                    {
                        int change = ("aeiou".Contains(text[i], StringComparison.Ordinal) ? up : 0) - (i > 0 && text[i] == text[i - 1] ? down : 0);
                        value = value + change < 0 ? 0 : value + change;
                        seen.Add(value);
                    }
                    return seen.Max();
                });
        }

        private static FunctionTask Merge(SeededRandom random)
        {
            int gap = random.Range(1, 3);
            int least = random.Range(4, 7);
            string statement = Fill("spans is a list of [start, end] pairs of whole numbers with start < end, in any order. Two spans belong together when they overlap, touch, or when the distance from the end of one to the start of the other is at most |A|; spans that belong together through other spans belong together as well. Join each such group into one span from its smallest start to its largest end. Return the joined spans whose length (end - start) is at least |B|, the longest first; spans of equal length are ordered by their start, the larger start first.", gap, least);
            string solution = Fill("def join_spans(spans):\n    joined = []\n    for start, end in sorted(spans):\n        if joined and start - joined[-1][1] <= |A|:\n            joined[-1][1] = max(joined[-1][1], end)\n        else:\n            joined.append([start, end])\n    long = [s for s in joined if s[1] - s[0] >= |B|]\n    return sorted(long, key=lambda s: (s[0] - s[1], -s[0]))", gap, least);
            return new FunctionTask("join_spans", "spans", statement, solution, new string[] { "[1] <= " + gap, "[1] < " + gap, "max(joined[-1][1], end)", "end", "-s[0]))", "s[0]))" },
                i => new JsonArray(new JsonArray(Enumerable.Range(0, i < 2 ? i : 2 + i / 2).Select(x =>
                {
                    int start = random.Range(0, 12 + 6 * i);
                    return (JsonNode)List(new int[] { start, start + random.Pick(new int[] { 1, 2, 4, least, least, 9 }) });
                }).ToArray())),
                a =>
                {
                    // Every place that is covered, or lies in a gap that joins, on one line of cells.
                    List<List<int>> spans = ((JsonArray)a[0]!).Select(Numbers).ToList();
                    List<List<int>> groups = spans.Select(s => new List<int>(s)).ToList();
                    bool changed = true;
                    while (changed)
                    {
                        changed = false;
                        for (int i = 0; i < groups.Count && !changed; i++)
                        {
                            for (int j = i + 1; j < groups.Count && !changed; j++)
                            {
                                if (Math.Max(groups[i][0], groups[j][0]) - Math.Min(groups[i][1], groups[j][1]) > gap) continue;
                                groups[i] = new List<int> { Math.Min(groups[i][0], groups[j][0]), Math.Max(groups[i][1], groups[j][1]) };
                                groups.RemoveAt(j);
                                changed = true;
                            }
                        }
                    }
                    return new JsonArray(groups.Where(g => g[1] - g[0] >= least).OrderByDescending(g => g[1] - g[0]).ThenByDescending(g => g[0]).Select(g => (JsonNode)List(g)).ToArray());
                });
        }

        private static FunctionTask Unfold(SeededRandom random)
        {
            bool even = random.Next(2) == 0;
            string statement = "code is a text of small letters, digits and square brackets. A number followed by a part in brackets stands for this part repeated that many times, and parts can be nested, as in 2[a3[b]]. There is one special rule: every " + (even ? "second" : "third") + " copy of a repeated part (copies number " + (even ? "2, 4, 6" : "3, 6, 9") + " and so on) is written backwards, after everything inside the part has been unfolded. Numbers can have several digits, and every bracket has a number in front of it. Return the unfolded text.";
            string solution = "def unfold(code):\n    stack = []\n    text = ''\n    number = 0\n    for c in code:\n        if c.isdigit():\n            number = number * 10 + int(c)\n        elif c == '[':\n            stack.append((text, number))\n            text = ''\n            number = 0\n        elif c == ']':\n            before, times = stack.pop()\n            copies = ''\n            for i in range(1, times + 1):\n                copies += text[::-1] if i % " + (even ? "2" : "3") + " == 0 else text\n            text = before + copies\n        else:\n            text += c\n    return text";
            return new FunctionTask("unfold", "code", statement, solution, new string[] { "text[::-1] if", "text if", "range(1, times + 1)", "range(times)", "number * 10 + int(c)", "int(c)" },
                i => new JsonArray(i < 2 ? Letters(random, "abcxyz", i) : i == 2 ? "10[ab]" : i == 3 ? "3[ab2[cd]]e" : Code(random, 2, 3)),
                a =>
                {
                    int at = 0;
                    return Unfolded((string)a[0]!, ref at, even ? 2 : 3);
                });
        }

        private static string Code(SeededRandom random, int depth, int parts)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < parts; i++)
            {
                if (depth > 0 && random.Next(2) == 0) sb.Append(random.Range(1, 5 - depth)).Append('[').Append(Code(random, depth - 1, 2)).Append(']');
                else sb.Append(Letters(random, "abcxyz", random.Range(1, 2)));
            }
            return sb.ToString();
        }

        private static string Unfolded(string code, ref int at, int turn)
        {
            StringBuilder sb = new StringBuilder();
            while (at < code.Length && code[at] != ']')
            {
                if (Char.IsLetter(code[at]))
                {
                    sb.Append(code[at++]);
                    continue;
                }
                int bracket = code.IndexOf('[', at);
                int times = Int32.Parse(code.AsSpan(at, bracket - at), System.Globalization.CultureInfo.InvariantCulture);
                at = bracket + 1;
                string part = Unfolded(code, ref at, turn);
                at++;
                string back = String.Concat(part.Reverse());
                for (int i = 0; i < times; i++) sb.Append((i + 1) % turn == 0 ? back : part);
            }
            return sb.ToString();
        }

        private static FunctionTask Ranking(SeededRandom random)
        {
            int bonus = random.Range(2, 5);
            string statement = Fill("results is a list of [name, points] pairs. A name can occur several times. The total of a name is the sum of its two best results, plus |A| if the name has more than two results. Rank the names by their total, the highest first. Names with equal totals share the same rank and are ordered by name, and the next rank after a shared one counts everybody before it: 1, 2, 2, 4. Return a list of [rank, name, total] in this order.", bonus);
            string solution = Fill("def ranking(results):\n    points = {}\n    for name, p in results:\n        points.setdefault(name, []).append(p)\n    totals = []\n    for name in points:\n        best = sorted(points[name], reverse=True)\n        total = sum(best[:2])\n        if len(best) > 2:\n            total += |A|\n        totals.append((-total, name))\n    totals.sort()\n    out = []\n    for i, (minus, name) in enumerate(totals):\n        if i > 0 and totals[i - 1][0] == minus:\n            rank = out[-1][0]\n        else:\n            rank = i + 1\n        out.append([rank, name, -minus])\n    return out", bonus);
            return new FunctionTask("ranking", "results", statement, solution, new string[] { "            rank = i + 1", "            rank = out[-1][0] + 1 if out else 1", "len(best) > 2", "len(best) >= 2", "sorted(points[name], reverse=True)", "points[name]" },
                i => new JsonArray(new JsonArray(Enumerable.Range(0, i < 2 ? i : 2 + i / 2).Select(x => (JsonNode)new JsonArray(random.Pick(new string[] { "ada", "bo", "cy", "dee", "eve", "flo" }.Take(3 + i / 4).ToArray()), random.Range(1, 6))).ToArray())),
                a =>
                {
                    Dictionary<string, int> totals = ((JsonArray)a[0]!).GroupBy(r => (string)r![0]!, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Select(r => (int)r![1]!).OrderByDescending(p => p).Take(2).Sum() + (g.Count() > 2 ? bonus : 0), StringComparer.Ordinal);
                    return new JsonArray(totals.OrderByDescending(t => t.Value).ThenBy(t => t.Key, StringComparer.Ordinal).Select(t => (JsonNode)new JsonArray(totals.Values.Count(v => v > t.Value) + 1, t.Key, t.Value)).ToArray());
                });
        }
    }
}

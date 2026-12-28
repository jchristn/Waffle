namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;

    /// <summary>
    /// Answers the competition problems from their text alone, by going through all possibilities instead of a formula.
    /// </summary>
    internal static class ContestReader
    {
        internal static string Solve(string prompt)
        {
            string text = prompt.Split("\n\nWork it out")[0];
            if (!text.StartsWith("Problem A: ", StringComparison.Ordinal)) return Answer(text);
            string[] parts = text.Split("\n\n");
            long sum = Enumerable.Range(0, parts.Length - 1).Sum(i => (i + 1) * Int64.Parse(Answer(parts[i].Substring(11)), System.Globalization.CultureInfo.InvariantCulture));
            return (sum % HardCases.Numbers(parts[^1])[^1]).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Answer(string text)
        {
            List<long> n = HardCases.Numbers(text);
            string? fraction = text.Contains("dice", StringComparison.Ordinal) ? Dice(text, n) : text.Contains("marbles", StringComparison.Ordinal) ? Marbles(text, n) : null;
            if (fraction != null) return fraction;
            BigInteger ret = text.StartsWith("What is the remainder when", StringComparison.Ordinal) ? Remainder(text) : text.StartsWith("A sequence starts", StringComparison.Ordinal) ? Recurrence(text, n) : text.Contains("remainder", StringComparison.Ordinal) ? Congruence(text, n)
                : text.Contains("arrangements", StringComparison.Ordinal) ? Arrange(text) : text.Contains("colors", StringComparison.Ordinal) ? Color(text, n) : text.Contains("straight line", StringComparison.Ordinal) ? Line(n)
                : text.Contains("-digit", StringComparison.Ordinal) ? Digits(text, n) : text.StartsWith("Let N", StringComparison.Ordinal) || text.Contains("divisors", StringComparison.Ordinal) || text.Contains("least common multiple", StringComparison.Ordinal) ? Divisors(text, n)
                : text.StartsWith("A walker", StringComparison.Ordinal) ? Walk(text, n) : text.Contains("corners", StringComparison.Ordinal) ? Shape(text, n) : text.Contains("sequence", StringComparison.Ordinal) ? Progression(text, n)
                : text.StartsWith("The equation", StringComparison.Ordinal) ? Roots(text) : text.Contains("triangle", StringComparison.Ordinal) ? Triangles(text, n) : Sums(text, n);
            return ret.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Ratio(long top, long bottom)
        {
            long gcd = (long)BigInteger.GreatestCommonDivisor(top, bottom);
            return top / gcd + "/" + bottom / gcd;
        }

        private static string Dice(string text, List<long> n)
        {
            int count = text.StartsWith("Two", StringComparison.Ordinal) ? 2 : text.StartsWith("Three", StringComparison.Ordinal) ? 3 : 4;
            long good = 0;
            long all = 0;
            foreach (int[] roll in Tuples(count, 1, (int)n[1]))
            {
                all++;
                long sum = roll.Sum();
                long last = n[^1];
                if (text.Contains("sum is at least", StringComparison.Ordinal) ? sum >= last : text.Contains("sum is", StringComparison.Ordinal) ? sum == last : text.Contains("differ by", StringComparison.Ordinal) ? roll.Max() - roll.Min() == last : roll.Aggregate(1L, (a, b) => a * b) % last == 0) good++;
            }
            return Ratio(good, all);
        }

        // Marbles have numbers; every set of drawn marbles is looked at.
        private static string Marbles(string text, List<long> n)
        {
            string colors = new string('r', (int)n[0]) + new string('g', (int)n[1]) + new string('b', text.Contains(" blue marbles", StringComparison.Ordinal) ? (int)n[2] : 0);
            int drawn = text.Contains("Two marbles", StringComparison.Ordinal) ? 2 : text.Contains("Three marbles", StringComparison.Ordinal) ? 3 : text.Contains("Four marbles", StringComparison.Ordinal) ? 4 : 5;
            long good = 0;
            long all = 0;
            void Draw(int from, string held)
            {
                if (held.Length == drawn)
                {
                    int red = held.Count(c => c == 'r');
                    if (drawn == 5 && (red < 1 || !held.Contains('b'))) return;
                    all++;
                    if (drawn == 2 ? held[0] == held[1] : drawn == 3 ? held.Distinct().Count() == 3 : drawn == 4 ? red >= 2 : red == 2) good++;
                    return;
                }
                for (int i = from; i < colors.Length; i++) Draw(i + 1, held + colors[i]);
            }
            Draw(0, "");
            return Ratio(good, all);
        }

        private static BigInteger Remainder(string text)
        {
            string sum = HardCases.One(text, "^What is the remainder when (.*) is divided by");
            BigInteger total = 0;
            foreach (string term in sum.Split(" + "))
            {
                List<long> n = HardCases.Numbers(term);
                total += BigInteger.Pow(n[0], (int)(n.Count == 2 ? n[1] : (long)BigInteger.Pow(n[1], (int)n[2])));
            }
            return total % HardCases.Numbers(text)[^1];
        }

        private static BigInteger Recurrence(string text, List<long> n)
        {
            string[]? one = HardCases.Groups(text, @"A sequence starts with a\(1\) = (\d+), and a\(n\) = (\d+) \* a\(n-1\) \+ (\d+) for every n above 1\. What is a\((\d+)\)\?");
            string[]? two = HardCases.Groups(text, @"A sequence starts with a\(1\) = (\d+) and a\(2\) = (\d+), and a\(n\) = (\d+) \* a\(n-1\) \+ (\d+) \* a\(n-2\)(?: \+ (\d+))? for every n above 2\. What is the remainder when a\((\d+)\) is divided by (\d+)\?");
            long[] v = (one ?? two!).Select(x => x.Length < 1 ? 0 : Int64.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            BigInteger a = v[0];
            if (one != null)
            {
                for (int i = 2; i <= v[3]; i++) a = v[1] * a + v[2];
                return a;
            }
            BigInteger b = v[1];
            for (long i = 3; i <= v[5]; i++)
            {
                BigInteger c = (v[2] * b + v[3] * a + v[4]) % v[6];
                a = b;
                b = c;
            }
            return b % v[6];
        }

        private static BigInteger Congruence(string text, List<long> n)
        {
            if (text.StartsWith("How many", StringComparison.Ordinal))
            {
                long count = 0;
                for (long x = 1; x <= n[1]; x++)
                    if ((x % n[3] == n[2] || x % n[5] == n[4]) && x % n[7] != n[6]) count++;
                return count;
            }
            long at = text.Contains("greater than", StringComparison.Ordinal) ? n[0] + 1 : 1;
            int first = at > 1 || text.Contains("greater than", StringComparison.Ordinal) ? 1 : 0;
            while (Enumerable.Range(0, (n.Count - first) / 2).Any(i => at % n[first + 2 * i + 1] != n[first + 2 * i])) at++;
            return at;
        }

        private static BigInteger Arrange(string text)
        {
            char[] letters = HardCases.One(text, "all the letters ((?:[A-Z] )+)").Where(Char.IsLetter).OrderBy(c => c).ToArray();
            string apart = text.Contains("no two equal letters", StringComparison.Ordinal) ? new string(letters) : text.Contains("no two", StringComparison.Ordinal) ? HardCases.One(text, "no two ([A-Z])s") + (text.Contains("and the two", StringComparison.Ordinal) ? HardCases.One(text, "and the two ([A-Z])s") : "") : "";
            long Place(string rest, char last)
            {
                return rest.Length < 1 ? 1 : rest.Distinct().Where(c => c != last || !apart.Contains(c)).Sum(c => Place(rest.Remove(rest.IndexOf(c), 1), c));
            }
            return Place(new string(letters), ' ');
        }

        private static BigInteger Color(string text, List<long> n)
        {
            bool wall = text.StartsWith("A wall", StringComparison.Ordinal);
            int count = (int)(wall ? n[1] : n[0]);
            int colors = (int)n[^1];
            if (wall)
            {
                // Column by column, over the pairs of colors of the last column.
                List<int[]> columns = Tuples(2, 1, colors).Where(c => c[0] != c[1]).ToList();
                Dictionary<int, long> ways = columns.ToDictionary(c => c[0] * 100 + c[1], c => 1L);
                for (int i = 1; i < count; i++) ways = columns.ToDictionary(c => c[0] * 100 + c[1], c => ways.Where(w => w.Key / 100 != c[0] && w.Key % 100 != c[1]).Sum(w => w.Value));
                return ways.Values.Sum();
            }
            bool circle = text.Contains("circle", StringComparison.Ordinal);
            bool feud = text.Contains("red chair", StringComparison.Ordinal);
            bool Fits(int a, int b)
            {
                return a != b && !(feud && a + b == 3);
            }
            long total = 0;
            for (int first = 1; first <= colors; first++)
            {
                long[] ways = Enumerable.Range(0, colors + 1).Select(c => c == first ? 1L : 0).ToArray();
                for (int i = 1; i < count; i++) ways = Enumerable.Range(0, colors + 1).Select(c => c == 0 ? 0 : Enumerable.Range(1, colors).Where(p => Fits(p, c)).Sum(p => ways[p])).ToArray();
                total += Enumerable.Range(1, colors).Where(c => !circle || Fits(c, first)).Sum(c => ways[c]);
            }
            return total;
        }

        // The line enters a new square or cube at every point where a coordinate is whole.
        private static BigInteger Line(List<long> n)
        {
            HashSet<BigInteger> stops = new HashSet<BigInteger>();
            BigInteger scale = n.Aggregate(BigInteger.One, (a, b) => a * b);
            foreach (long side in n)
                for (long i = 1; i < side; i++) stops.Add(scale / side * i);
            return stops.Count + 1;
        }

        private static BigInteger Digits(string text, List<long> n)
        {
            int length = text.Contains("three-digit", StringComparison.Ordinal) ? 3 : text.Contains("four-digit", StringComparison.Ordinal) ? 4 : 5;
            long from = (long)BigInteger.Pow(10, length - 1);
            long count = 0;
            for (long x = from; x < 10 * from; x++)
            {
                string s = x.ToString(System.Globalization.CultureInfo.InvariantCulture);
                bool good = text.Contains("digit sum", StringComparison.Ordinal) ? s.Sum(c => c - '0') == n[0] && (!text.Contains("even", StringComparison.Ordinal) || x % 2 == 0) : x % n[0] == 0 && n.Skip(1).All(d => s.Contains((char)('0' + d)));
                if (good) count++;
            }
            return count;
        }

        private static BigInteger Divisors(string text, List<long> n)
        {
            if (!text.StartsWith("Let N", StringComparison.Ordinal))
            {
                long value = n[^1] == 1 ? n[0] : n[^1];
                List<long> divisors = LongRange(1, value).Where(d => value % d == 0).ToList();
                return text.Contains("pairs", StringComparison.Ordinal) ? divisors.Sum(a => (long)divisors.Count(b => a / BigInteger.GreatestCommonDivisor(a, b) * b == value)) : divisors.Count;
            }
            List<BigInteger> all = new List<BigInteger> { 1 };
            foreach (string power in HardCases.One(text, @"^Let N = ([^.]*)\.").Split(" * "))
            {
                List<long> p = HardCases.Numbers(power);
                all = Enumerable.Range(0, (int)p[1] + 1).SelectMany(e => all.Select(d => d * BigInteger.Pow(p[0], e))).ToList();
            }
            return all.Count(d => d % n[^1] == 0 && !(text.Contains("perfect squares", StringComparison.Ordinal) && Square(d)));
        }

        private static bool Square(BigInteger value)
        {
            BigInteger low = 0;
            BigInteger high = value + 1;
            while (high - low > 1)
            {
                BigInteger middle = (low + high) / 2;
                if (middle * middle <= value) low = middle;
                else high = middle;
            }
            return low * low == value;
        }

        private static BigInteger Walk(string text, List<long> n)
        {
            int width = (int)n[2];
            int height = (int)n[3];
            int turns = text.Contains("change direction", StringComparison.Ordinal) ? (int)n[^1] : -1;
            HashSet<int> closed = new HashSet<int>();
            if (text.Contains("must not pass", StringComparison.Ordinal))
                for (int i = 4; i < n.Count; i += 2) closed.Add((int)(n[i] * 100 + n[i + 1]));
            Dictionary<string, long> known = new Dictionary<string, long>(StringComparer.Ordinal);
            long From(int x, int y, int left, int before)
            {
                if (x > width || y > height || left < -1 || (turns >= 0 && left < 0) || closed.Contains(x * 100 + y)) return 0;
                if (x == width && y == height) return turns < 0 || left == 0 ? 1 : 0;
                string key = x + " " + y + " " + left + " " + before;
                long ret;
                if (known.TryGetValue(key, out ret)) return ret;
                ret = From(x + 1, y, turns < 0 || before != 2 ? left : left - 1, 1) + From(x, y + 1, turns < 0 || before != 1 ? left : left - 1, 2);
                known[key] = ret;
                return ret;
            }
            return From(0, 0, turns, 0);
        }

        // Every point with whole coordinates is tested against the edges.
        private static BigInteger Shape(string text, List<long> n)
        {
            List<long[]> p = Enumerable.Range(0, n.Count / 2).Select(i => new long[] { n[2 * i], n[2 * i + 1] }).ToList();
            long edge = 0;
            long inside = 0;
            for (long x = p.Min(c => c[0]); x <= p.Max(c => c[0]); x++)
            {
                for (long y = p.Min(c => c[1]); y <= p.Max(c => c[1]); y++)
                {
                    bool on = false;
                    bool within = false;
                    for (int i = 0; i < p.Count; i++)
                    {
                        long[] a = p[i];
                        long[] b = p[(i + 1) % p.Count];
                        long cross = (b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0]);
                        if (cross == 0 && x >= Math.Min(a[0], b[0]) && x <= Math.Max(a[0], b[0]) && y >= Math.Min(a[1], b[1]) && y <= Math.Max(a[1], b[1])) on = true;
                        if ((a[1] > y) != (b[1] > y) && (cross > 0) == (b[1] > a[1])) within = !within;
                    }
                    if (on) edge++;
                    else if (within) inside++;
                }
            }
            // The area follows from the counted points by Pick's theorem.
            return text.Contains("twice its area", StringComparison.Ordinal) ? 2 * inside + edge - 2 : text.Contains("boundary", StringComparison.Ordinal) ? edge : inside;
        }

        private static BigInteger Progression(string text, List<long> n)
        {
            if (text.StartsWith("What is the sum of the first", StringComparison.Ordinal))
            {
                long total = 0;
                for (long i = 0; i < n[0]; i++) total += n[1] + i * n[4];
                return total;
            }
            long limit = n[8];
            HashSet<long> a = LongRange(0, limit).Select(i => n[0] + i * n[3]).Where(x => x <= limit).ToHashSet();
            HashSet<long> b = LongRange(0, limit).Select(i => n[4] + i * n[7]).Where(x => x <= limit).ToHashSet();
            List<long> both = a.Where(b.Contains).ToList();
            return text.StartsWith("How many", StringComparison.Ordinal) || text.Contains("How many numbers", StringComparison.Ordinal) ? both.Count : text.Contains("exactly one", StringComparison.Ordinal) ? a.Union(b).Except(both).Sum() : both.Sum();
        }

        // The sum of the powers of the roots is the trace of the power of the companion matrix.
        private static BigInteger Roots(string text)
        {
            string[]? two = HardCases.Groups(text, @"The equation x\^2 - (\d+)x \+ (\d+) = 0 .*What is r\^(\d+) .*");
            string[] v = two ?? HardCases.Groups(text, @"The equation x\^3 - (\d+)x\^2 \+ (\d+)x - (\d+) = 0 .*What is r\^(\d+) .*")!;
            long[] c = v.Select(x => Int64.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            BigInteger[][] m = two != null ? new BigInteger[][] { new BigInteger[] { c[0], -c[1] }, new BigInteger[] { 1, 0 } } : new BigInteger[][] { new BigInteger[] { c[0], -c[1], c[2] }, new BigInteger[] { 1, 0, 0 }, new BigInteger[] { 0, 1, 0 } };
            BigInteger[][] power = m;
            for (int i = 1; i < c[^1]; i++) power = power.Select(row => Enumerable.Range(0, m.Length).Select(k => row.Select((x, j) => x * m[j][k]).Aggregate(BigInteger.Add)).ToArray()).ToArray();
            return power.Select((row, i) => row[i]).Aggregate(BigInteger.Add);
        }

        private static BigInteger Triangles(string text, List<long> n)
        {
            if (text.StartsWith("Two sides", StringComparison.Ordinal)) return LongRange(1, n[0] + n[1]).Count(c => c + n[0] > n[1] && c + n[1] > n[0] && n[0] + n[1] > c);
            long count = 0;
            for (long c = 1; c <= n[0]; c++)
                for (long b = 1; b <= c; b++)
                    for (long a = 1; a <= b; a++)
                        if (a + b > c && (text.Contains("longest side", StringComparison.Ordinal) ? c == n[0] : a + b + c == n[0]) && (!text.Contains("three different", StringComparison.Ordinal) || (a < b && b < c))) count++;
            return count;
        }

        private static BigInteger Sums(string text, List<long> n)
        {
            long count = 0;
            if (text.StartsWith("In how many ways", StringComparison.Ordinal))
            {
                for (long a = 1; a < n[0]; a++)
                    for (long b = a + 1; a + b < n[0]; b++)
                        for (long c = b + 1; a + b + c < n[0]; c++)
                            if (n[0] - a - b - c > c) count++;
                return count;
            }
            bool four = text.Contains("quadruples", StringComparison.Ordinal);
            long total = four ? n[0] : n[^1];
            long low = four ? 0 : n[0];
            long high = !four && n.Count == 3 ? n[1] : total;
            for (long x = four ? n[1] : 0; x <= (four ? total : 0); x++)
                for (long y = four ? n[2] : low; y <= (four ? total : high); y++)
                    for (long z = low; z <= high; z++)
                    {
                        long rest = total - x - y - z;
                        if (rest >= low && rest <= (four ? n[^1] : high)) count++;
                    }
            return count;
        }

        private static IEnumerable<long> LongRange(long from, long count)
        {
            for (long i = 0; i < count; i++) yield return from + i;
        }

        private static IEnumerable<int[]> Tuples(int count, int from, int to)
        {
            IEnumerable<int[]> ret = new int[][] { Array.Empty<int>() };
            for (int i = 0; i < count; i++) ret = ret.SelectMany(t => Enumerable.Range(from, to - from + 1).Select(v => t.Append(v).ToArray()));
            return ret;
        }
    }
}

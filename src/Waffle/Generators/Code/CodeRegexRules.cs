namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The harder specifications of code.regex, levels 3 to 5: texts of a few letters that meet 3 to 5 rules at once, about counts, neighbors
    /// and places. Each rule is a test in code and a part of a pattern, and the two are compared on every text that a case uses. For every
    /// rule there are near misses that break this rule only.
    /// </summary>
    public static class CodeRegexRules
    {
        private const int _Kinds = 8;

        /// <summary>
        /// A seeded specification.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="level">Level, 3 to 5. Clamped.</param>
        /// <returns>Specification.</returns>
        public static RegexSpec Build(SeededRandom random, int level)
        {
            ArgumentNullException.ThrowIfNull(random);
            int rules = Math.Clamp(level, 3, 5);
            for (int attempt = 0; attempt < 50000; attempt++)
            {
                string letters = random.Pick(new string[] { "abc", "xyz", "kmp", "rst" });
                int least = random.Range(4, 5);
                int most = random.Range(8, 10);
                List<Func<string, bool>> tests = new List<Func<string, bool>>();
                List<string> parts = new List<string>();
                List<string> texts = new List<string>();
                foreach (int kind in random.Sample(Enumerable.Range(0, _Kinds).ToList(), rules)) texts.Add(Rule(random, kind, letters, tests, parts));
                // Every rule is needed when enough texts break that rule and keep all others.
                if (Enumerable.Range(0, 400).Count(i => Meets(Draw(random, letters, least, most), tests)) < 5) continue;
                List<string> pool = Enumerable.Range(0, 2500).Select(i => Draw(random, letters, least, most)).Distinct(StringComparer.Ordinal).ToList();
                List<string> right = pool.Where(s => Meets(s, tests)).ToList();
                List<List<string>> near = tests.Select(t => pool.Where(s => !t(s) && tests.All(o => o == t || o(s))).ToList()).ToList();
                if (right.Count < 40 || near.Any(n => n.Count < 10)) continue;
                List<string> shorter = pool.Select(s => s.Substring(0, least - 1)).Distinct(StringComparer.Ordinal).Where(s => tests.All(t => t(s))).ToList();
                List<string> longer = Enumerable.Range(0, 1500).Select(i => Draw(random, letters, most + 1, most + 1)).Distinct(StringComparer.Ordinal).Where(s => tests.All(t => t(s))).ToList();
                if (shorter.Count < 1 || longer.Count < 2) continue;
                string all = "[" + letters + "]";
                RegexSpec ret = new RegexSpec
                {
                    Family = "rules",
                    Description = "every text of " + least + " to " + most + " letters that has only the letters " + letters[0] + ", " + letters[1] + " and " + letters[2] + " and for which all of these are true:\n- " + String.Join("\n- ", texts) + "\n\nIt must match no other text",
                    Reference = String.Concat(parts) + all + "{" + least + "," + most + "}",
                    Loose = all + "+",
                    Positive = () => random.Pick(right)
                };
                foreach (List<string> n in near) ret.Negatives.Add(() => random.Pick(n));
                ret.Negatives.Add(() => random.Pick(longer));
                ret.Negatives.Add(() => random.Pick(shorter));
                // The letters between the first and the last one are free enough that any of them can be exchanged for a foreign one.
                ret.Negatives.Add(() => Foreign(random, random.Pick(right)));
                return ret;
            }
            throw new InvalidOperationException("code.regex: no rules found.");
        }

        private static string Rule(SeededRandom random, int kind, string letters, List<Func<string, bool>> tests, List<string> parts)
        {
            List<char> l = random.Shuffle(letters);
            string a = l[0].ToString();
            string b = l[1].ToString();
            string not = "[^" + a + "]*";
            int n;
            switch (kind)
            {
                case 0:
                    tests.Add(s => s.Count(c => c == a[0]) % 2 == 0);
                    parts.Add("(?=" + not + "(?:" + a + not + a + not + ")*$)");
                    return "The number of " + a + " is even. Zero is even.";
                case 1:
                    n = random.Range(1, 2);
                    tests.Add(s => s.Count(c => c == a[0]) == n);
                    parts.Add("(?=" + not + "(?:" + a + not + "){" + n + "}$)");
                    return "It has exactly " + (n == 1 ? "one " + a : "two " + a) + ".";
                case 2:
                    tests.Add(s => !s.Contains(a + b, StringComparison.Ordinal));
                    parts.Add("(?!.*" + a + b + ")");
                    return "No " + a + " is followed directly by " + b + ".";
                case 3:
                    tests.Add(s => s[0] == s[^1]);
                    parts.Add("(?=(.).*\\1$)");
                    return "The first and the last letter are the same.";
                case 4:
                    n = random.Range(2, 4);
                    tests.Add(s => s.Length >= n && s[^n] == a[0]);
                    parts.Add("(?=.*" + a + ".{" + (n - 1) + "}$)");
                    return "The " + new string[] { "second", "third", "fourth" }[n - 2] + " letter from the end is " + a + ".";
                case 5:
                    tests.Add(s => s.LastIndexOf(a[0]) <= s.LastIndexOf(b[0]));
                    parts.Add("(?!.*" + a + "[^" + b + "]*$)");
                    return "After every " + a + ", the letter " + b + " comes somewhere later, not always directly.";
                case 6:
                    tests.Add(s => !letters.Any(c => s.Contains(new string(c, 2), StringComparison.Ordinal)));
                    parts.Add("(?!.*(?:" + String.Join("|", letters.Select(c => c.ToString() + c)) + "))");
                    return "No letter stands directly next to the same letter.";
                default:
                    tests.Add(s => s.Contains(a, StringComparison.Ordinal) && s.Contains(b, StringComparison.Ordinal) && s.IndexOf(a[0]) < s.IndexOf(b[0]));
                    parts.Add("(?=[^" + a + b + "]*" + a + ".*" + b + ")");
                    return "It has at least one " + a + " and at least one " + b + ", and the first " + a + " comes before the first " + b + ".";
            }
        }

        private static string Draw(SeededRandom random, string letters, int least, int most)
        {
            StringBuilder sb = new StringBuilder();
            int length = random.Range(least, most);
            for (int i = 0; i < length; i++) sb.Append(letters[random.Next(letters.Length)]);
            return sb.ToString();
        }

        private static bool Meets(string text, List<Func<string, bool>> tests)
        {
            return tests.All(t => t(text));
        }

        private static string Foreign(SeededRandom random, string text)
        {
            int at = random.Range(0, text.Length - 1);
            return text.Substring(0, at) + random.Pick(new string[] { "e", "g", "7", "-" }) + text.Substring(at + 1);
        }
    }
}

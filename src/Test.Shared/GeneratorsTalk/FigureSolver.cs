namespace Test.Shared.GeneratorsTalk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Solves the races, probabilities, overlapping courses and questions about long notes a second time, from the prompt alone.
    /// </summary>
    internal static class FigureSolver
    {
        internal static string Race(string text)
        {
            string facts = text.Split("\n\n")[0];
            List<string> stated = facts.Substring(facts.IndexOf(". ", StringComparison.Ordinal) + 2).Split(". ", StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim().TrimEnd('.')).ToList();
            string ordinal = TalkCases.One(text, @"Question 1: Who finished (\w+)\?");
            int place = Array.IndexOf(new string[] { "first", "second", "third" }, ordinal);
            List<string> changed = new List<string>(stated);
            Match flip = TalkCases.Find(text, @"Suppose instead that (.+?), and every other statement");
            if (flip.Success)
            {
                string now = flip.Groups[1].Value;
                string old = now.Contains("slower", StringComparison.Ordinal) ? now.Replace("slower", "faster", StringComparison.Ordinal) : now.Replace("faster", "slower", StringComparison.Ordinal);
                changed[changed.IndexOf(old)] = now;
            }
            foreach (Match m in TalkCases.FindAll(text, "^- Instead of \"(.+)\\.\" it is: \"(.+)\\.\"$")) changed[changed.IndexOf(m.Groups[1].Value)] = m.Groups[2].Value;
            return "ORIGINAL: " + At(stated, place) + "\nCHANGED: " + At(changed, place);
        }

        // Who is at a place, after going over the statements until every time is known.
        private static string At(List<string> statements, int place)
        {
            Dictionary<string, double> time = new Dictionary<string, double>(StringComparer.Ordinal);
            for (int round = 0; round < statements.Count; round++)
            {
                foreach (string s in statements)
                {
                    Match m = TalkCases.Find(s, @"^(\w+) (?:finished in|needed) (\d+) minutes?$");
                    if (m.Success) time[m.Groups[1].Value] = TalkCases.Int(m, 2);
                    m = TalkCases.Find(s, @"^The time of (\w+) was exactly halfway between those of (\w+) and (\w+)$");
                    if (m.Success && time.ContainsKey(m.Groups[2].Value) && time.ContainsKey(m.Groups[3].Value)) time[m.Groups[1].Value] = (time[m.Groups[2].Value] + time[m.Groups[3].Value]) / 2;
                    m = TalkCases.Find(s, @"^(\w+) (?:finished|was|needed) (\d+) minutes? (after|slower than|more than|before|faster than|less than) (\w+)$");
                    if (!m.Success) continue;
                    int sign = m.Groups[3].Value == "after" || m.Groups[3].Value == "slower than" || m.Groups[3].Value == "more than" ? 1 : -1;
                    int n = sign * TalkCases.Int(m, 2);
                    string a = m.Groups[1].Value;
                    string b = m.Groups[4].Value;
                    if (time.ContainsKey(b)) time[a] = time[b] + n;
                    else if (time.ContainsKey(a)) time[b] = time[a] - n;
                }
            }
            if (time.Count != statements.Count) throw new InvalidOperationException("times are open: " + String.Join("; ", statements));
            double at = time.Values.Order().ElementAt(place);
            return time.Single(t => t.Value == at).Key;
        }

        // Goes through every ball, or every one of 10,000 pieces.
        internal static string Chance(string text)
        {
            List<Match> machines = TalkCases.FindAll(text, @"Machine (\w) makes (\d+)% of them, and (\d+)%");
            string source = TalkCases.Find(text, @"(?:machine|picked box|took box) (\w)\?").Groups[1].Value;
            if (machines.Count > 0)
            {
                Dictionary<string, int> faulty = machines.ToDictionary(m => m.Groups[1].Value, m => Enumerable.Range(0, 100 * TalkCases.Int(m, 2)).Count(i => i % 100 < TalkCases.Int(m, 3)), StringComparer.Ordinal);
                return faulty[source] + "/" + faulty.Values.Sum();
            }

            int draws = text.Contains("draw two balls", StringComparison.Ordinal) ? 2 : 1;
            bool third = text.Contains("third ball", StringComparison.Ordinal);
            List<Match> boxes = TalkCases.FindAll(text, @"Box (\w) has (\d+) red and (\d+) ");
            Match die = TalkCases.Find(text, @"When it shows (a 6|a 5 or a 6), they take box (\w)");
            BigInteger top = 0;
            BigInteger bottom = 1;
            BigInteger seenTop = 0;
            BigInteger seenBottom = 1;
            foreach (Match b in boxes)
            {
                int weight = 1;
                if (die.Success)
                {
                    int sides = die.Groups[1].Value == "a 6" ? 1 : 2;
                    weight = die.Groups[2].Value == b.Groups[1].Value ? sides : 6 - sides;
                }
                int red = TalkCases.Int(b, 2);
                int all = red + TalkCases.Int(b, 3);
                int ways = 0;
                int seen = 0;
                int hit = 0;
                // Every order of three different balls; the first ones are red when their number is small.
                for (int i = 0; i < all; i++)
                    for (int j = 0; j < all; j++)
                        for (int k = 0; k < all; k++)
                        {
                            if (i == j || j == k || i == k) continue;
                            ways++;
                            if (i >= red || (draws == 2 && j >= red)) continue;
                            seen++;
                            if (third ? k < red : b.Groups[1].Value == source) hit++;
                        }
                seenTop = seenTop * ways + (BigInteger)weight * seen * seenBottom;
                seenBottom *= ways;
                top = top * ways + (BigInteger)weight * hit * bottom;
                bottom *= ways;
            }
            return top * seenBottom + "/" + bottom * seenTop;
        }

        // Writes the question as a sum of multiples of the statements and adds up their numbers the same way.
        internal static string Courses(string text)
        {
            string intro = text.Split("\n\n")[0];
            List<string> courses = TalkCases.One(intro, @"take courses: (.+?)\. Nobody").Replace(" and ", ", ", StringComparison.Ordinal).Split(", ").ToList();
            List<double[]> rows = new List<double[]>();
            List<double> counts = new List<double>();
            Match everybody = TalkCases.Find(intro, @"There are (\d+) people");
            if (everybody.Success)
            {
                rows.Add(Parts(courses, "are there"));
                counts.Add(TalkCases.Int(everybody, 1));
            }
            foreach (Match m in TalkCases.FindAll(text, @"^- (\d+) people (.+)\.$"))
            {
                rows.Add(Parts(courses, m.Groups[2].Value));
                counts.Add(TalkCases.Int(m, 1));
            }
            double[] asked = Parts(courses, TalkCases.One(text, @"How many people (.+)\?"));

            // One equation for each part, one unknown for each statement.
            int n = rows.Count;
            List<double[]> eq = Enumerable.Range(0, asked.Length).Select(p => rows.Select(r => r[p]).Append(asked[p]).ToArray()).ToList();
            double[] factor = new double[n];
            int at = 0;
            for (int col = 0; col < n; col++)
            {
                int pivot = Enumerable.Range(at, eq.Count - at).OrderByDescending(i => Math.Abs(eq[i][col])).First();
                if (Math.Abs(eq[pivot][col]) < 1e-9) throw new InvalidOperationException("a statement is not needed in: " + text);
                double[] row = eq[pivot];
                eq[pivot] = eq[at];
                eq[at] = row.Select(v => v / row[col]).ToArray();
                for (int i = 0; i < eq.Count; i++)
                {
                    double f = eq[i][col];
                    if (i != at && f != 0) eq[i] = eq[i].Select((v, k) => v - f * eq[at][k]).ToArray();
                }
                at++;
            }
            if (eq.Skip(at).Any(e => Math.Abs(e[n]) > 1e-9)) throw new InvalidOperationException("the statements do not settle: " + text);
            for (int i = 0; i < n; i++) factor[i] = eq[i][n];
            if (factor.Any(f => Math.Abs(f) < 1e-9)) throw new InvalidOperationException("a statement is not needed in: " + text);
            return Math.Round(factor.Select((f, i) => f * counts[i]).Sum()).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static double[] Parts(List<string> courses, string who)
        {
            List<int> named = Enumerable.Range(0, courses.Count).Where(i => TalkCases.Find(who, @"\b" + courses[i] + @"\b").Success).OrderBy(i => who.IndexOf(courses[i], StringComparison.Ordinal)).ToList();
            bool Counts(List<int> takes)
            {
                if (who == "are there") return true;
                if (who == "take none of the courses") return takes.Count == 0;
                if (who == "take exactly one course") return takes.Count == 1;
                if (who == "take exactly two courses") return takes.Count == 2;
                if (who == "take two or more courses") return takes.Count >= 2;
                if (who.StartsWith("take all ", StringComparison.Ordinal)) return takes.Count == courses.Count;
                if (who.Contains(" and no other course", StringComparison.Ordinal)) return takes.Count == 1 && takes[0] == named[0];
                if (who.Contains(" but not ", StringComparison.Ordinal)) return takes.Contains(named[0]) && !takes.Contains(named[1]);
                if (who.Contains(", namely ", StringComparison.Ordinal)) return takes.Count == 2 && named.All(takes.Contains);
                if (who.Contains(" or both", StringComparison.Ordinal)) return named.Any(takes.Contains);
                if (who.StartsWith("take both ", StringComparison.Ordinal)) return named.All(takes.Contains);
                if (named.Count == 1 && who == "take " + courses[named[0]]) return takes.Contains(named[0]);
                throw new InvalidOperationException("unknown group: " + who);
            }

            return Enumerable.Range(0, 1 << courses.Count).Select(p => Counts(Enumerable.Range(0, courses.Count).Where(i => (p & (1 << i)) != 0).ToList()) ? 1.0 : 0.0).ToArray();
        }

        internal static string Present(string text)
        {
            string question = text.Substring(text.LastIndexOf("Question: ", StringComparison.Ordinal));
            string notes = text.Substring(0, text.Length - question.Length);
            string name = TalkCases.One(question, @"(?:does|can|code of) ((?:the )?\w+ \w+(?: vault)?)(?: work| be reached| have|\?)");
            Match m = Regex.Match(notes, Regex.Escape(name) + @" (?:works in room|can be reached at extension|has locker|is) (\d+)\.", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TalkCases.Timeout);
            return m.Success ? m.Groups[1].Value : "NOT STATED";
        }
    }
}

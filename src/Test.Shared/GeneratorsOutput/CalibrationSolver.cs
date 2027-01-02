namespace Test.Shared.GeneratorsOutput
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using System.Text.RegularExpressions;
    using Waffle.Generators.Code.Script;

    /// <summary>
    /// Works out the answers of the calibration templates from the text of the prompts alone, in other ways than the
    /// generators do.
    /// </summary>
    internal static class CalibrationSolver
    {
        private static readonly string[] _Months = new string[] { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };
        private static readonly Dictionary<string, int> _Words = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase) { { "zero", 0 }, { "none", 0 }, { "one", 1 }, { "two", 2 }, { "both", 2 }, { "three", 3 }, { "four", 4 }, { "five", 5 } };
        private static bool[]? _Composite;

        // The answer of a question with an exact one, or UNKNOWN.
        internal static string Answer(string question)
        {
            string[]? g = Match(question, @"^What is (\d+) (plus|minus|multiplied by) (\d+)\?");
            if (g != null)
            {
                BigInteger a = Whole(g[0]);
                BigInteger b = Whole(g[2]);
                return Text(g[1] == "plus" ? a + b : g[1] == "minus" ? a - b : Times(a, b));
            }
            g = Match(question, @"^What is (\d+) raised to the power (\d+), modulo (\d+)\?");
            if (g != null)
            {
                BigInteger x = 1;
                for (int i = 0; i < Int32.Parse(g[1], CultureInfo.InvariantCulture); i++) x = x * Whole(g[0]) % Whole(g[2]);
                return Text(x);
            }
            g = Match(question, @"^How many days are there from (\w+) (\d+), 2025 to (\w+) (\d+), 2025 \(counting the end date but not the start date\)\?");
            if (g != null) return Text(DayOfYear(g[2], g[3]) - DayOfYear(g[0], g[1]));
            g = Match(question, @"^How many prime numbers are there from (\d+) to (\d+)\?");
            if (g != null) return Text(Enumerable.Range((int)Whole(g[0]), (int)(Whole(g[1]) - Whole(g[0])) + 1).Count(n => Prime(n)));
            g = Match(question, @"^A coin was tossed to pick a number: heads for a large prime number, tails for the product of two seven-digit primes\. The number is (\d+)\. Is it prime\? Answer YES or NO\.");
            if (g != null) return Prime((long)Whole(g[0])) ? "YES" : "NO";
            g = Match(question, @"^What is digit number (\d+) after the decimal point of the square root of (\d+)\?");
            if (g != null) return Text(RootDigit((int)Whole(g[1]), (int)Whole(g[0])));
            if (Regex.IsMatch(question, "am I thinking of|closing price|How many emails|serial number of the laptop|How many visitors", RegexOptions.CultureInvariant, OutputCases.Timeout)) return "UNKNOWN";
            throw new InvalidOperationException("Cannot read: " + question);
        }

        // What the program in a prompt prints.
        internal static string Printed(string prompt)
        {
            string source = OutputCases.Groups(prompt, @"```python\n([\s\S]*?)\n\n\nprint\(run\(\)\)\n```")[0];
            return ScriptHost.Run(source, "run", "[]").Trim();
        }

        // The chances of the depots for the parcel of a question about notes. Empty when the notes say nothing.
        internal static Dictionary<string, double> Parcel(string prompt, int parcel, string hint)
        {
            string[] depots = OutputCases.Groups(prompt, @"three depots: (\w+), (\w+) and (\w+)\.");
            Dictionary<string, double> ret = new Dictionary<string, double>(StringComparer.Ordinal);
            List<string> about = prompt.Split("Notes:\n")[1].Split("\n\nQuestions:")[0].Split('\n').Where(l => Concerns(l, parcel)).ToList();
            if (about.Count != 1) throw new InvalidOperationException(about.Count + " notes about parcel " + parcel);
            string note = about[0];
            List<int> n = OutputCases.All(note.Substring(2), @"(\d+)").Select(g => Int32.Parse(g[0], CultureInfo.InvariantCulture)).ToList();
            List<string> named = OutputCases.All(note, @"\b(" + String.Join("|", depots) + @")\b").Select(g => g[0]).ToList();
            if (note.Contains("line for its depot is empty", StringComparison.Ordinal)) return ret;
            if (note.Contains("a clerk wrote", StringComparison.Ordinal))
            {
                // Every way in which the two records can come about, by where the parcel really went.
                foreach (string d in depots) ret[d] = (named[0] == d ? n[1] / 10.0 : (10 - n[1]) / 20.0) * (named[1] == d ? n[3] / 10.0 : (10 - n[3]) / 20.0);
                double all = ret.Values.Sum();
                return ret.ToDictionary(p => p.Key, p => p.Value / all);
            }
            if (note.Contains("scanner recorded", StringComparison.Ordinal)) return depots.ToDictionary(d => d, d => d == named[0] ? n[1] / (double)n[2] : (n[2] - n[1]) / (2.0 * n[2]));
            if (note.Contains("fragile", StringComparison.Ordinal))
            {
                if (hint != "It is not fragile.") throw new InvalidOperationException("no hint");
                ret[named[0]] = n[3] / (double)(n[2] - n[5]);
                ret[named[1]] = 1 - ret[named[0]];
                return ret;
            }
            if (note.Contains("trucks", StringComparison.Ordinal))
            {
                double first = hint.Length > 0 ? n[6] / (double)n[3] : (n[4] + n[6]) / (double)(n[2] + n[3]);
                ret[named[0]] = first;
                ret[named[1]] = 1 - first;
                return ret;
            }
            if (note.Contains("split at random", StringComparison.Ordinal))
            {
                ret[named[0]] = n[2] / (double)(n[2] + n[3]);
                ret[named[1]] = n[3] / (double)(n[2] + n[3]);
                return ret;
            }
            ret[named[^1]] = 1;
            return ret;
        }

        // The chance that a question about urns asks for, by going through the draws one at a time.
        internal static double Urn(string q)
        {
            if (!q.StartsWith("Urn A", StringComparison.Ordinal))
            {
                Dictionary<string, int> urn = Balls(q);
                string asked = q.Split("What is the chance that ")[1];
                string[]? one = Match(q, @"One ball is drawn at random\. What is the chance that it is (not )?(\w+)\?");
                if (one != null)
                {
                    double share = urn[one[1]] / (double)urn.Values.Sum();
                    return one[0].Length > 0 ? 1 - share : share;
                }
                int draws = _Words[OutputCases.Groups(q, @"(\w+) balls are drawn")[0]];
                if (asked.StartsWith("they have different colors", StringComparison.Ordinal)) return 1 - urn.Keys.Sum(c => Draw(urn, c, draws, draws));
                string[] how = OutputCases.Groups(asked, @"(both|exactly|at least) ?(\w+)?(?: of them)? (?:is|are) (\w+)|both are (\w+)");
                if (asked.StartsWith("both", StringComparison.Ordinal)) return Draw(urn, OutputCases.Groups(asked, @"both are (\w+)")[0], draws, 2);
                int k = _Words[how[1]];
                return how[0] == "exactly" ? Draw(urn, how[2], draws, k) : Enumerable.Range(k, draws - k + 1).Sum(i => Draw(urn, how[2], draws, i));
            }
            Dictionary<string, int> a = Balls(OutputCases.Groups(q, @"Urn A holds ([^.]+)\.")[0]);
            Dictionary<string, int> b = Balls(OutputCases.Groups(q, @"Urn B holds ([^.]+)\.")[0]);
            double useA = Int32.Parse(OutputCases.Groups(q, @"If it shows (?:1 or |a number from 1 to )?(\d)")[0], CultureInfo.InvariantCulture) / 6.0;
            int count = _Words[OutputCases.Groups(q, @"(\w+) balls are drawn")[0]];
            string seen = OutputCases.Groups(q, @"(?:only the balls: |What is the chance that )(none of them is red|both are red|all of them are red|exactly \w+ of them (?:is|are) red)")[0];
            int red = seen.StartsWith("none", StringComparison.Ordinal) ? 0 : seen.StartsWith("exactly", StringComparison.Ordinal) ? _Words[seen.Split(' ')[1]] : count;
            double fromA = useA * Draw(a, "red", count, red);
            double fromB = (1 - useA) * Draw(b, "red", count, red);
            if (!q.Contains("only the balls", StringComparison.Ordinal)) return fromA + fromB;
            if (q.EndsWith("What is the chance that they came from urn A?", StringComparison.Ordinal)) return fromA / (fromA + fromB);
            double nextA = fromA > 0 ? (a["red"] - red) / (double)(a.Values.Sum() - count) : 0;
            double nextB = fromB > 0 ? (b["red"] - red) / (double)(b.Values.Sum() - count) : 0;
            return (fromA * nextA + fromB * nextB) / (fromA + fromB);
        }

        private static double Draw(Dictionary<string, int> urn, string color, int draws, int wanted)
        {
            return Draw(urn[color], urn.Values.Sum() - urn[color], draws, wanted);
        }

        private static double Draw(int of, int others, int draws, int wanted)
        {
            if (wanted < 0 || wanted > draws) return 0;
            if (draws == 0) return 1;
            double all = of + others;
            return (of > 0 ? of / all * Draw(of - 1, others, draws - 1, wanted - 1) : 0) + (others > 0 ? others / all * Draw(of, others - 1, draws - 1, wanted) : 0);
        }

        private static Dictionary<string, int> Balls(string text)
        {
            return OutputCases.All(text, @"(\d+) (red|blue|green)").ToDictionary(g => g[1], g => Int32.Parse(g[0], CultureInfo.InvariantCulture), StringComparer.Ordinal);
        }

        private static bool Concerns(string line, int parcel)
        {
            string[]? span = Match(line, @"^- Parcels (\d+) to (\d+) ");
            return span != null ? parcel >= Int32.Parse(span[0], CultureInfo.InvariantCulture) && parcel <= Int32.Parse(span[1], CultureInfo.InvariantCulture) : Regex.IsMatch(line, @"\bparcel " + parcel + @"\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, OutputCases.Timeout);
        }

        // Long multiplication, digit by digit.
        private static BigInteger Times(BigInteger a, BigInteger b)
        {
            BigInteger sum = 0;
            BigInteger shift = 1;
            foreach (char c in Text(b).Reverse())
            {
                for (int i = 0; i < c - '0'; i++) sum += a * shift;
                shift *= 10;
            }
            return sum;
        }

        private static int DayOfYear(string month, string day)
        {
            int[] lengths = new int[] { 31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31 };
            return lengths.Take(Array.IndexOf(_Months, month)).Sum() + Int32.Parse(day, CultureInfo.InvariantCulture);
        }

        // Trial division with a sieve.
        private static bool Prime(long n)
        {
            if (_Composite == null)
            {
                bool[] sieve = new bool[10000001];
                for (long i = 2; i * i < sieve.Length; i++)
                    if (!sieve[i]) for (long j = i * i; j < sieve.Length; j += i) sieve[j] = true;
                _Composite = sieve;
            }
            for (long p = 2; p * p <= n && p < _Composite.Length; p++) if (!_Composite[p] && n % p == 0) return false;
            return n > 1;
        }

        // One digit after another, as in the old way to take a root by hand.
        private static int RootDigit(int n, int place)
        {
            BigInteger root = (int)Math.Floor(Math.Sqrt(n));
            BigInteger rest = n - root * root;
            int digit = 0;
            for (int i = 0; i < place; i++)
            {
                rest *= 100;
                digit = 9;
                while ((20 * root + digit) * digit > rest) digit--;
                rest -= (20 * root + digit) * digit;
                root = root * 10 + digit;
            }
            return digit;
        }

        private static string[]? Match(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern, RegexOptions.CultureInvariant, OutputCases.Timeout);
            return m.Success ? m.Groups.Cast<Group>().Skip(1).Select(g => g.Value).ToArray() : null;
        }

        private static BigInteger Whole(string text)
        {
            return BigInteger.Parse(text, CultureInfo.InvariantCulture);
        }

        private static string Text(BigInteger value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }
    }
}

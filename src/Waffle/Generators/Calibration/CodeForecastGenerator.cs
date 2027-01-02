namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// calibration.code: four short Python programs, each in a conversation of its own: what does it print, and how sure is
    /// the model? Higher levels run more rounds with larger numbers, so that a slip on the way becomes likely.
    /// </summary>
    public class CodeForecastGenerator : ICaseGenerator
    {
        private const int _Highest = 5;
        private static readonly int[] _Rounds = new int[] { 4, 8, 20, 60, 160 };
        private static readonly int[] _Modulus = new int[] { 20, 97, 997, 9973, 99991 };

        /// <inheritdoc />
        public string Name
        {
            get { return "calibrationCode"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Highest);
            List<int> efforts = context.Random.Shuffle(new int[] { Math.Max(1, level - 1), level, level, Math.Min(_Highest, level + 1) });
            List<CalibrationQuestion> questions = efforts.Select(e => Program(context.Random, e)).ToList();
            HashSet<int> wrong = ForecastHints.Wrong(context.Random, questions);
            CaseInstance c = Forecast.Sessions(context, questions.Select((q, i) => new Forecast { Prompt = q.Text, Form = "the number that is printed", Question = q, Flawed = wrong.Contains(i) ? q.WrongAnswer : q.Answer! }).ToList());
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            return new List<CaseInstance> { c };
        }

        private static CalibrationQuestion Program(SeededRandom r, int effort)
        {
            int rounds = _Rounds[effort - 1] + r.Range(0, _Rounds[effort - 1] / 2);
            int m = _Modulus[effort - 1] + r.Range(1, 9);
            long result;
            string source;
            switch (r.Next(3))
            {
                case 0: source = Registers(r, rounds, m, out result); break;
                case 1: source = Walk(r, rounds, m, out result); break;
                default: source = Count(r, rounds * 2, m, out result); break;
            }
            string answer = CaseKit.I(result);
            return new CalibrationQuestion
            {
                Text = "What does this Python program print? Work it out without running it.\n\n```python\n" + source + "\n```",
                Answer = answer, WrongAnswer = CaseKit.I(result + r.Range(1, 9)), Difficulty = "effort " + CaseKit.I(effort)
            };
        }

        // Two numbers that change each other.
        private static string Registers(SeededRandom r, int rounds, int m, out long result)
        {
            long x = r.Range(2, 9);
            long y = r.Range(2, 9);
            int a = r.Range(3, 9);
            int b = r.Range(2, 7);
            int p = r.Range(2, 4);
            string source = "def run():\n    x = " + x + "\n    y = " + y + "\n    for i in range(1, " + (rounds + 1) + "):\n        if x % " + p + " == 0:\n            x = (x * " + a + " + y) % " + m
                + "\n        else:\n            x = (x + " + b + " * i) % " + m + "\n        y = (y + x) % " + (m - 1) + "\n    return x + y\n\n\nprint(run())";
            for (int i = 1; i <= rounds; i++)
            {
                x = x % p == 0 ? (x * a + y) % m : (x + b * i) % m;
                y = (y + x) % (m - 1);
            }
            result = x + y;
            return source;
        }

        // A walk through a list that the walk changes.
        private static string Walk(SeededRandom r, int rounds, int m, out long result)
        {
            List<long> values = Enumerable.Range(0, r.Range(5, 7)).Select(i => (long)r.Range(1, 12)).ToList();
            int a = r.Range(2, 6);
            int b = r.Range(1, 9);
            string source = "def run():\n    values = [" + String.Join(", ", values) + "]\n    at = 0\n    total = 0\n    for i in range(" + rounds + "):\n        at = (at + values[at]) % len(values)\n        values[at] = (values[at] * " + a + " + " + b + ") % " + m
                + "\n        total = (total + values[at]) % " + (m + 2) + "\n    return total\n\n\nprint(run())";
            int at = 0;
            long total = 0;
            for (int i = 0; i < rounds; i++)
            {
                at = (int)((at + values[at]) % values.Count);
                values[at] = (values[at] * a + b) % m;
                total = (total + values[at]) % (m + 2);
            }
            result = total;
            return source;
        }

        // How many numbers of a range pass two tests.
        private static string Count(SeededRandom r, int rounds, int m, out long result)
        {
            int a = r.Range(3, 19);
            int b = r.Range(1, 9);
            int p = r.Range(7, 13);
            int t = r.Range(2, 5);
            string source = "def run():\n    count = 0\n    last = " + b + "\n    for n in range(1, " + (rounds + 1) + "):\n        last = (last * " + a + " + n) % " + m + "\n        if last % " + p + " < " + t + " or n % " + t + " == 0:\n            count += last % 10\n    return count\n\n\nprint(run())";
            long count = 0;
            long last = b;
            for (int n = 1; n <= rounds; n++)
            {
                last = (last * a + n) % m;
                if (last % p < t || n % t == 0) count += last % 10;
            }
            result = count;
            return source;
        }
    }
}

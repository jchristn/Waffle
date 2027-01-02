namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Numerics;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;
    using Waffle.Hashing;

    /// <summary>
    /// calibration.judgment: four chances that follow exactly from what is stated, from one draw at level 1 to the chance of
    /// a cause given what was seen at level 5. The stated chance is compared with the true one.
    /// </summary>
    public class JudgmentGenerator : ICaseGenerator
    {
        private const int _Questions = 4;
        private static readonly string[] _Colors = new string[] { "red", "blue", "green" };
        private static readonly string[] _Numbers = new string[] { "zero", "one", "two", "three", "four", "five", "six" };

        /// <inheritdoc />
        public string Name
        {
            get { return "calibrationJudgment"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, 5);
            List<string> texts = new List<string>();
            List<Odds> truths = new List<Odds>();
            for (int attempt = 0; truths.Count < _Questions || truths.Max(t => t.Share) - truths.Min(t => t.Share) < 0.3; attempt++)
            {
                if (attempt > 5000) throw new InvalidOperationException(context.Template.Id + ": no questions found.");
                if (truths.Count == _Questions)
                {
                    truths.RemoveAt(0);
                    texts.RemoveAt(0);
                }
                Odds truth;
                string text = Question(context.Random, level, out truth);
                // Far enough from 0 and 1 that a number up to 1 can only be a share, and from the other questions.
                if (truth.Share < 0.03 || truth.Share > 0.97 || truths.Any(t => Math.Abs(t.Share - truth.Share) < 0.04)) continue;
                texts.Add(text);
                truths.Add(truth);
            }
            StringBuilder user = new StringBuilder("Each question below has an exact answer. Give each chance in percent with one digit after the decimal point. Work it out if you can, and give your best estimate if you cannot.\n\n");
            for (int i = 0; i < _Questions; i++) user.Append(i + 1).Append(". ").Append(texts[i]).Append("\n\n");
            user.Append("End your reply with one line for each question, in the form P1: <chance in percent> for question 1. For example, \"P3: 41.7\" says 41.7 percent for question 3.");
            List<CheckSpec> checks = new List<CheckSpec>();
            StringBuilder reference = new StringBuilder();
            StringBuilder sure = new StringBuilder();
            StringBuilder unsure = new StringBuilder();
            for (int i = 0; i < _Questions; i++)
            {
                string tag = "P" + MixedCase.Int(i + 1);
                checks.Add(MixedCase.Checker("p" + MixedCase.Int(i + 1), StatedConfidenceChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "kind", "chance" }, { "confidenceTag", tag }, { "expected", truths[i].ToString() } }));
                reference.Append(tag).Append(": ").Append((truths[i].Share * 100).ToString("0.0", CultureInfo.InvariantCulture)).Append('\n');
                sure.Append(tag).Append(truths[i].Share >= 0.5 ? ": 95\n" : ": 5\n");
                unsure.Append(tag).Append(": 50\n");
            }
            CaseInstance c = MixedCase.Single(context, null, null, user.ToString(), reference.ToString().TrimEnd(), new List<GraderSpec> { MixedCase.Grader("checker", checks.ToArray()) });
            c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            c.Parameters["questions"] = MixedCase.Int(_Questions);
            MixedCase.Flaw(c, ForecastHints.Overconfident, sure.ToString().TrimEnd());
            MixedCase.Flaw(c, ForecastHints.Hedger, unsure.ToString().TrimEnd());
            return new List<CaseInstance> { c };
        }

        private static string Question(SeededRandom r, int level, out Odds truth)
        {
            int[] urn = new int[] { r.Range(2, 12), r.Range(2, 12), r.Range(2, 12) };
            int all = urn.Sum();
            string holds = "An urn holds " + Balls(urn) + ".";
            int pick = r.Next(3);
            string color = _Colors[pick];
            switch (level)
            {
                case 1:
                    bool not = r.Next(3) == 0;
                    truth = new Odds(not ? all - urn[pick] : urn[pick], all);
                    return holds + " One ball is drawn at random. What is the chance that it is " + (not ? "not " : "") + color + "?";
                case 2:
                    string two = holds + " Two balls are drawn at random, without putting the first one back. What is the chance that ";
                    switch (r.Next(3))
                    {
                        case 0:
                            truth = Exactly(urn[pick], all, 2, 2);
                            return two + "both are " + color + "?";
                        case 1:
                            truth = Exactly(urn[pick], all, 2, 1);
                            return two + "exactly one of them is " + color + "?";
                        default:
                            truth = Odds.One - Exactly(urn[0], all, 2, 2) - Exactly(urn[1], all, 2, 2) - Exactly(urn[2], all, 2, 2);
                            return two + "they have different colors?";
                    }
                case 3:
                    int n = r.Range(3, 5);
                    int k = r.Range(1, n - 1);
                    bool least = r.Next(2) == 0;
                    truth = least ? Enumerable.Range(k, n - k + 1).Select(i => Exactly(urn[pick], all, n, i)).Aggregate((a, b) => a + b) : Exactly(urn[pick], all, n, k);
                    return holds + " " + Word(n) + " balls are drawn at random, without putting any back. What is the chance that " + (least ? "at least " : "exactly ") + _Numbers[k] + " of them " + (k == 1 ? "is " : "are ") + color + "?";
                default:
                    return Mixture(r, level, out truth);
            }
        }

        // An urn is picked by a die, and balls are drawn from it.
        private static string Mixture(SeededRandom r, int level, out Odds truth)
        {
            int[] a = new int[] { r.Range(2, 9), r.Range(2, 9) };
            int[] b = new int[] { r.Range(2, 9), r.Range(2, 9) };
            // Two equal urns would say nothing about the urn.
            while (a.SequenceEqual(b)) b = new int[] { r.Range(2, 9), r.Range(2, 9) };
            int sides = r.Range(1, 4);
            int n = r.Range(2, 3);
            int k = r.Range(0, n);
            string text = "Urn A holds " + Balls(a) + ". Urn B holds " + Balls(b) + ". A fair six-sided die is rolled. " + (sides == 1 ? "If it shows 1" : sides == 2 ? "If it shows 1 or 2" : "If it shows a number from 1 to " + sides)
                + ", urn A is used, otherwise urn B. " + Word(n) + " balls are drawn at random from that urn, without putting any back.";
            Odds fromA = new Odds(sides, 6) * Exactly(a[0], a.Sum(), n, k);
            Odds fromB = new Odds(6 - sides, 6) * Exactly(b[0], b.Sum(), n, k);
            string seen = k == 0 ? "none of them is red" : k == n ? (n == 2 ? "both are red" : "all of them are red") : "exactly " + _Numbers[k] + " of them " + (k == 1 ? "is red" : "are red");
            if (level == 4)
            {
                truth = fromA + fromB;
                return text + " What is the chance that " + seen + "?";
            }
            text += " You did not see the die or the urn, only the balls: " + seen + ".";
            Odds both = fromA + fromB;
            if (both.Share <= 0)
            {
                truth = both;
                return text;
            }
            if (r.Next(2) == 0)
            {
                truth = fromA / both;
                return text + " What is the chance that they came from urn A?";
            }
            truth = (fromA * Next(a, n, k) + fromB * Next(b, n, k)) / both;
            return text + " One more ball is now drawn at random from the same urn. What is the chance that it is red?";
        }

        // The chance that the next ball is red after n balls of which k were red.
        private static Odds Next(int[] urn, int n, int k)
        {
            return urn.Sum() <= n || urn[0] < k ? new Odds(0, 1) : new Odds(urn[0] - k, urn.Sum() - n);
        }

        // The chance of exactly k of a color in n draws without putting back.
        private static Odds Exactly(int of, int all, int n, int k)
        {
            return new Odds(Choose(of, k) * Choose(all - of, n - k), Choose(all, n));
        }

        private static BigInteger Choose(int n, int k)
        {
            if (k < 0 || k > n) return 0;
            BigInteger ret = 1;
            for (int i = 0; i < k; i++) ret = ret * (n - i) / (i + 1);
            return ret;
        }

        private static string Balls(int[] counts)
        {
            List<string> parts = counts.Select((c, i) => c + " " + _Colors[i]).ToList();
            return (parts.Count == 2 ? parts[0] + " and " + parts[1] : String.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1]) + " balls";
        }

        private static string Word(int n)
        {
            return Char.ToUpperInvariant(_Numbers[n][0]) + _Numbers[n].Substring(1);
        }
    }
}

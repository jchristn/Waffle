namespace Waffle.Generators.Reasoning.Chance
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Numerics;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// reasoning.probability.bayes: which of several sources something came from, after something about it was seen. The key is an
    /// exact fraction. Level 1: two boxes and one draw. Level 2: two machines with their shares and faults. Level 3: three
    /// machines. Level 4: two boxes that are not equally likely, and two draws without putting back. Level 5: three boxes, two draws, and the
    /// probability that a third draw is red as well.
    /// </summary>
    public class BayesGenerator : ICaseGenerator
    {
        /// <summary>
        /// How far a decimal number may be from the exact probability.
        /// </summary>
        public const string Tolerance = "0.0001";

        private const int _Levels = 5;
        private static readonly string[] _Goods = new string[] { "bolts", "lamps", "bottles", "switches", "batteries", "cups" };
        private static readonly string[] _Others = new string[] { "blue", "green", "white", "black" };

        /// <inheritdoc />
        public string Name
        {
            get { return "reasoningBayes"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Levels);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                CaseInstance? c = level == 2 || level == 3 ? Machines(context, level) : Boxes(context, level);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("reasoning.probability.bayes: no numbers found.");
        }

        private static CaseInstance? Machines(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int count = level;
            string goods = random.Pick(_Goods);
            List<int> shares = Shares(random, count);
            List<int> faults = random.Sample(Enumerable.Range(1, 12).ToList(), count);
            int asked = random.Next(count);
            // The machine asked for has neither the largest share and most faults nor the smallest of both.
            if (shares[asked] == shares.Max() == (faults[asked] == faults.Max())) return null;
            int top = shares[asked] * faults[asked];
            int all = Enumerable.Range(0, count).Sum(i => shares[i] * faults[i]);
            List<string> names = new List<string> { "A", "B", "C" };
            string prompt = "A factory makes " + goods + " on " + CaseKit.I(count) + " machines. " + String.Join(" ", Enumerable.Range(0, count).Select(i => "Machine " + names[i] + " makes " + CaseKit.I(shares[i]) + "% of them, and " + CaseKit.I(faults[i]) + "% of what it makes is faulty."))
                + " One of all the " + goods + " is picked at random and turns out to be faulty. What is the probability that it was made on machine " + names[asked] + "?";
            return Make(context, level, prompt, top, all, faults[asked], 100, "machines");
        }

        private static CaseInstance? Boxes(GeneratorContext context, int level)
        {
            SeededRandom random = context.Random;
            int count = level == 5 ? 3 : 2;
            string other = random.Pick(_Others);
            List<int> red = Enumerable.Range(0, count).Select(i => random.Range(level == 5 ? 3 : 2, 8)).ToList();
            List<int> rest = Enumerable.Range(0, count).Select(i => random.Range(2, 8)).ToList();
            List<int> weights = Enumerable.Repeat(1, count).ToList();
            if (level == 4) weights = random.Pick(new List<List<int>> { new List<int> { 1, 2 }, new List<int> { 2, 1 }, new List<int> { 1, 5 }, new List<int> { 5, 1 } });
            if (red.Distinct().Count() < count || Enumerable.Range(0, count).Any(i => red[i] == rest[i])) return null;
            int draws = level == 1 ? 1 : 2;

            // The chance of seeing only red balls from each box, over a common denominator.
            List<BigInteger> tops = new List<BigInteger>();
            List<BigInteger> bottoms = new List<BigInteger>();
            for (int i = 0; i < count; i++)
            {
                BigInteger top = weights[i];
                BigInteger bottom = 1;
                for (int d = 0; d < draws; d++)
                {
                    top *= red[i] - d;
                    bottom *= red[i] + rest[i] - d;
                }
                tops.Add(top);
                bottoms.Add(bottom);
            }
            BigInteger common = bottoms.Aggregate(BigInteger.One, (a, b) => a * b);
            List<BigInteger> likely = tops.Select((t, i) => t * (common / bottoms[i])).ToList();
            BigInteger all = likely.Aggregate(BigInteger.Zero, (a, b) => a + b);
            int asked = random.Next(count);
            BigInteger key = likely[asked];
            if (level == 5)
            {
                // Each box gives a red ball again with (red - 2) of (all - 2).
                BigInteger left = Enumerable.Range(0, count).Aggregate(BigInteger.One, (a, i) => a * (red[i] + rest[i] - 2));
                key = Enumerable.Range(0, count).Aggregate(BigInteger.Zero, (a, i) => a + likely[i] * (red[i] - 2) * (left / (red[i] + rest[i] - 2)));
                all *= left;
            }

            List<string> names = new List<string> { "A", "B", "C" };
            string prompt = "There are " + (count == 2 ? "two" : "three") + " boxes. " + String.Join(" ", Enumerable.Range(0, count).Select(i => "Box " + names[i] + " has " + CaseKit.I(red[i]) + " red and " + CaseKit.I(rest[i]) + " " + other + " balls."));
            if (level == 4)
            {
                int small = weights.Min();
                int sides = weights.Sum() == 3 ? 2 : 1;
                int rare = weights.IndexOf(small);
                prompt += " Somebody rolls a fair die with six sides. When it shows " + (sides == 1 ? "a 6" : "a 5 or a 6") + ", they take box " + names[rare] + ", and otherwise box " + names[1 - rare] + ".";
            }
            else prompt += " Somebody picks one of the boxes at random, each with the same probability.";
            if (level == 1) prompt += " They draw one ball from it at random, and it is red. What is the probability that they picked box " + names[asked] + "?";
            else prompt += " You cannot see which box it is. They draw two balls from it at random, one after the other, without putting the first one back. Both are red. "
                + (level == 4 ? "What is the probability that they took box " + names[asked] + "?" : "Now they draw a third ball from the same box, again without putting anything back. What is the probability that it is red too?");
            return Make(context, level, prompt, key, all, red[asked], red[asked] + rest[asked], "boxes");
        }

        private static CaseInstance? Make(GeneratorContext context, int level, string question, BigInteger top, BigInteger bottom, int slipTop, int slipBottom, string story)
        {
            BigInteger divisor = BigInteger.GreatestCommonDivisor(top, bottom);
            top /= divisor;
            bottom /= divisor;
            if (bottom > (level == 5 ? 20000 : 3000) || bottom < 4 || top.IsZero || top == bottom || top * slipBottom == bottom * slipTop) return null;
            string expected = top.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + bottom.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string prompt = question + "\n\nWork it out. Then give the probability on a final line in the form ANSWER: <probability>. Write it as an exact fraction, reduced or not, or as a decimal number with at least four digits after the point, or in percent with at least two digits after the point.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "ANSWER: " + expected);
            CheckSpec check = LevelKit.Answer("answer", "number", expected, null);
            check.Args!["tolerance"] = Tolerance;
            CaseKit.Grader(c, "checker", check);
            // Takes the chance of what was seen for the chance of the source.
            CaseKit.Flaw(CaseKit.Turn(c), LevelKit.Guesser, "ANSWER: " + CaseKit.I(slipTop) + "/" + CaseKit.I(slipBottom));
            c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            c.Parameters["story"] = story;
            c.Parameters["answer"] = expected;
            return c;
        }

        // Different shares in steps of five percent that add up to 100.
        private static List<int> Shares(SeededRandom random, int count)
        {
            while (true)
            {
                List<int> ret = Enumerable.Range(0, count - 1).Select(i => random.Range(2, 15) * 5).ToList();
                ret.Add(100 - ret.Sum());
                if (ret[count - 1] >= 10 && ret.Distinct().Count() == count) return ret;
            }
        }
    }
}

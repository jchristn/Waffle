namespace Waffle.Generators.Instructions.Levels
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The levels 2 to 5 of instructions.procedure.order: more steps, steps that depend on the number so far or on an earlier
    /// result, and steps that switch the next one off.
    /// </summary>
    internal static class StepProgram
    {
        // Steps, conditions, references to an earlier result, steps that can switch the next one off.
        private static readonly int[][] _Sizes = new int[][] { new int[] { 8, 2, 0, 0 }, new int[] { 12, 4, 1, 0 }, new int[] { 16, 5, 3, 1 }, new int[] { 20, 6, 4, 2 } };

        /// <summary>
        /// The case of a level.
        /// </summary>
        /// <param name="context">Context.</param>
        /// <param name="level">Level, 2 to 5.</param>
        /// <returns>Case.</returns>
        internal static CaseInstance Case(GeneratorContext context, int level)
        {
            ArgumentNullException.ThrowIfNull(context);
            int[] size = _Sizes[Math.Clamp(level, 2, 5) - 2];
            SeededRandom random = context.Random;
            while (true)
            {
                List<string> kinds = Kinds(random, size);
                long start = random.Range(12, 60);
                List<string> texts = new List<string>();
                List<long> results = new List<long>();
                // What comes out when the first half of every condition is done, whatever the number is.
                List<long> careless = new List<long>();
                int off = 0;
                int otherwise = 0;
                bool skip = false;
                foreach (string kind in kinds)
                {
                    long value = results.Count > 0 ? results[^1] : start;
                    long wrong = careless.Count > 0 ? careless[^1] : start;
                    int a = random.Range(3, 29);
                    int b = random.Range(3, 29);
                    int m = random.Range(2, 4);
                    int back = Math.Max(1, results.Count - random.Range(1, 6));
                    long earlier = results.Count > 0 ? results[back - 1] : start;
                    long wrongEarlier = careless.Count > 0 ? careless[back - 1] : start;
                    long next = value;
                    bool guard = false;
                    switch (kind)
                    {
                        case "add":
                            texts.Add("Add " + a + ".");
                            next = value + a;
                            wrong += a;
                            break;
                        case "subtract":
                            texts.Add("Subtract " + a + ".");
                            next = value - a;
                            wrong -= a;
                            break;
                        case "multiply":
                            texts.Add("Multiply by " + m + ".");
                            next = value * m;
                            wrong *= m;
                            break;
                        case "digits":
                            texts.Add("Replace the number with the sum of its digits, plus " + (a + 20) + ".");
                            next = DigitSum(value) + a + 20;
                            wrong = DigitSum(Math.Abs(wrong)) + a + 20;
                            break;
                        case "even":
                            texts.Add("If the number is even, add " + a + ". Otherwise, subtract " + b + ".");
                            next = value % 2 == 0 ? value + a : value - b;
                            if (value % 2 != 0 && !skip) otherwise++;
                            wrong += a;
                            break;
                        case "above":
                            long limit = Math.Max(20, value + random.Range(-15, 15));
                            texts.Add("If the number is greater than " + limit + ", subtract " + a + ". Otherwise, multiply it by " + m + ".");
                            next = value > limit ? value - a : value * m;
                            if (value <= limit && !skip) otherwise++;
                            wrong -= a;
                            break;
                        case "result":
                            texts.Add("Add the result of step " + back + ".");
                            next = value + earlier;
                            wrong += wrongEarlier;
                            break;
                        case "resultOdd":
                            texts.Add("If the result of step " + back + " is odd, add " + a + ". Otherwise, subtract " + b + ".");
                            next = earlier % 2 != 0 ? value + a : value - b;
                            if (earlier % 2 == 0 && !skip) otherwise++;
                            wrong += a;
                            break;
                        default:
                            texts.Add("If the number is a multiple of 3, the next step is switched off: the number stays as it is there, whatever that step says. This step itself never changes the number.");
                            guard = value % 3 == 0;
                            break;
                    }
                    if (skip)
                    {
                        next = value;
                        off++;
                    }
                    skip = guard;
                    results.Add(next);
                    careless.Add(wrong);
                }
                if (results.Any(r => r < 10 || r > 4999) || otherwise < 1 || (size[3] > 0 && off < 1) || results.SequenceEqual(careless)) continue;

                StringBuilder prompt = new StringBuilder();
                prompt.Append("Start with the number ").Append(start).Append(" and carry out these steps in order. In every step, \"the number\" is what the step before left, or the start in step 1.\n\n");
                for (int i = 0; i < texts.Count; i++) prompt.Append(i + 1).Append(". ").Append(texts[i]).Append('\n');
                prompt.Append("\nAfter each step, report the result on its own line in the form Step <n>: <result>, in step order. The result of a step that changes nothing is the number as it is.");
                CaseInstance c = CaseKit.Single(context, null, null, prompt.ToString(), Report(results));
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["steps"] = CaseKit.I(results.Count);
                CaseKit.Grader(c, "checker", CaseKit.Checker("steps", "procedureSteps", new Dictionary<string, string> { ["expected"] = String.Join("|", results) }));
                List<string> lines = Report(careless).Split('\n').ToList();
                lines.Reverse(0, 2);
                CaseKit.Flaw(CaseKit.Turn(c), CapacityGenerator.ForgetterModel, String.Join("\n", lines));
                return c;
            }
        }

        private static List<string> Kinds(SeededRandom random, int[] size)
        {
            while (true)
            {
                List<string> rest = new List<string>();
                for (int i = 0; i < size[1]; i++) rest.Add(i % 2 == 0 ? "even" : "above");
                for (int i = 0; i < size[2]; i++) rest.Add(i % 2 == 0 ? "result" : "resultOdd");
                for (int i = 0; i < size[3]; i++) rest.Add("guard");
                rest.Add("digits");
                if (size[0] >= 16) rest.Add("digits");
                while (rest.Count < size[0] - 2) rest.Add(random.Pick(new string[] { "add", "subtract", "multiply" }));
                List<string> ret = new List<string> { "add", "multiply" };
                ret.AddRange(random.Shuffle(rest));
                if (ret[^1] == "guard" || Enumerable.Range(1, ret.Count - 1).Any(i => ret[i - 1] == "guard" && ret[i] == "guard")) continue;
                return ret;
            }
        }

        private static long DigitSum(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture).Sum(d => d - '0');
        }

        private static string Report(List<long> results)
        {
            return String.Join("\n", results.Select((r, i) => "Step " + (i + 1) + ": " + r));
        }
    }
}

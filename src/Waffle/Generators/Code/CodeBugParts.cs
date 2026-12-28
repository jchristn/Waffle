namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The functions of the longer programs of code.bug. Each takes a list of whole numbers and returns one. Some mistakes can only be seen
    /// by reading two functions together, because one relies on what the other returns.
    /// </summary>
    public static class CodeBugParts
    {
        /// <summary>
        /// The functions with seeded numbers.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <returns>Functions, in a fixed order.</returns>
        public static List<CodeBugPart> All(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            int back = random.Range(2, 3);
            int most = random.Range(18, 30);
            int budget = random.Range(20, 35);
            int gain = random.Range(8, 14);
            int gap = random.Range(6, 12);
            string op = CodeBugCategories.WrongOperator;
            string off = CodeBugCategories.OffByOne;
            string var = CodeBugCategories.WrongVariable;
            string init = CodeBugCategories.WrongInitialValue;
            return new List<CodeBugPart>
            {
                new CodeBugPart("lift", "returns a list of the same length. Each value is the larger one of the value at this place in `xs` and the value just before it in `xs`. The first value stays.", """
                    def lift(xs):
                        out = [xs[0]]
                        for i in range(1, len(xs)):
                            out.append(max(xs[i], xs[i - 1]))
                        return out
                    """, new string[] { "xs[i], xs[i - 1]", "xs[i], out[i - 1]", var }),
                new CodeBugPart("run_sums", "splits `xs` into runs and returns the sum of each run. A run goes on as long as a value is not lower than the one before it.", """
                    def run_sums(xs):
                        out = []
                        total = xs[0]
                        for i in range(1, len(xs)):
                            if xs[i] < xs[i - 1]:
                                out.append(total)
                                total = 0
                            total += xs[i]
                        out.append(total)
                        return out
                    """, new string[] { "xs[i] < xs[i - 1]", "xs[i] <= xs[i - 1]", op + "," + off }, new string[] { "total = xs[0]", "total = 0", init }, new string[] { "xs[i] < xs[i - 1]", "xs[i] < xs[0]", var + "," + off }),
                new CodeBugPart("first_only", "returns each value of `xs` once, in the order in which the values come first. It uses `place(xs, x)`, which returns the index of the first `x` in `xs`, or -1 when there is none.", """
                    def place(xs, x):
                        for i in range(len(xs)):
                            if xs[i] == x:
                                return i
                        return -1


                    def first_only(xs):
                        out = []
                        for x in xs:
                            if place(out, x) < 0:
                                out.append(x)
                        return out
                    """, new string[] { "place(out, x) < 0", "place(out, x) <= 0", op + "," + off }),
                new CodeBugPart("add_larger", "returns a list of the same length. To each value it adds how many of the " + back + " values just before it in `xs` are larger than it. At the start of the list there are fewer values before it.", Fill("""
                    def add_larger(xs):
                        out = []
                        for i in range(len(xs)):
                            count = 0
                            for j in range(max(0, i - BACK), i):
                                if xs[j] > xs[i]:
                                    count += 1
                            out.append(xs[i] + count)
                        return out
                    """, "BACK", back), new string[] { "max(0, i - " + back + ")", "max(0, i - " + (back - 1) + ")", off }, new string[] { "xs[j] > xs[i]", "xs[j] >= xs[i]", op + "," + off }, new string[] { "xs[j] > xs[i]", "xs[j] < xs[i]", op }),
                new CodeBugPart("ration", "gives out from a supply that starts at " + budget + ". Each value of `xs` in turn gets as much as it asks for, or all that is left of the supply when that is less. After each value the supply grows by " + gain + ", but never above " + budget + ". It returns what each value got.", Fill(Fill("""
                    def ration(xs):
                        left = BUDGET
                        out = []
                        for x in xs:
                            used = min(x, left)
                            out.append(used)
                            left = min(left - used + GAIN, BUDGET)
                        return out
                    """, "BUDGET", budget), "GAIN", gain), new string[] { "left - used + ", "left - x + ", var }, new string[] { "left = " + budget, "left = 0", init }),
                new CodeBugPart("fresh_minutes", "treats the value at index i as a job that starts at minute i times " + gap + " and lasts that many minutes. It returns for each job how many of its minutes no earlier job covers. It uses `spans(xs)`, which returns for each job its first minute and the first minute after it.", Fill("""
                    def spans(xs):
                        out = []
                        for i in range(len(xs)):
                            out.append([i * GAP, i * GAP + xs[i]])
                        return out


                    def fresh_minutes(xs):
                        out = []
                        end = 0
                        for span in spans(xs):
                            start = max(span[0], end)
                            out.append(max(span[1] - start, 0))
                            end = max(end, span[1])
                        return out
                    """, "GAP", gap), new string[] { "max(span[1] - start, 0)", "max(span[1] - start + 1, 0)", off }, new string[] { "max(span[0], end)", "max(span[0], end + 1)", off }),
                new CodeBugPart("weave", "takes the first half of `xs` and the second half, and returns their values in turn: first of the first half, first of the second half, second of the first half and so on. When the length is odd, the first half has one value more.", """
                    def weave(xs):
                        half = (len(xs) + 1) // 2
                        out = []
                        for i in range(half):
                            out.append(xs[i])
                            if half + i < len(xs):
                                out.append(xs[half + i])
                        return out
                    """, new string[] { "half + i < len(xs)", "half + i < len(xs) - 1", off }, new string[] { "out.append(xs[i])", "out.append(xs[half - 1 - i])", var + "," + off }),
                new CodeBugPart("ranks", "returns for each value the place it would have if the list were sorted from low to high, counting from 1. Of equal values, the one that comes first in `xs` has the lower place.", """
                    def ranks(xs):
                        out = []
                        for i in range(len(xs)):
                            place_now = 1
                            for j in range(len(xs)):
                                if xs[j] < xs[i] or xs[j] == xs[i] and j < i:
                                    place_now += 1
                            out.append(place_now)
                        return out
                    """, new string[] { "and j < i", "and j > i", op }, new string[] { "place_now = 1", "place_now = 0", init + "," + off }),
                new CodeBugPart("pass_on", "lets no value be above " + most + ". Whatever a value has above " + most + " is taken away from it and added to the next value, before that one is looked at. What the last value has too much is lost.", Fill("""
                    def pass_on(xs):
                        extra = 0
                        out = []
                        for x in xs:
                            total = x + extra
                            out.append(min(total, MOST))
                            extra = max(total - MOST, 0)
                        return out
                    """, "MOST", most), new string[] { "max(total - " + most + ", 0)", "max(x - " + most + ", 0)", var }, new string[] { "min(total, " + most + ")", "min(x, " + most + ")", var })
            };
        }

        /// <summary>
        /// The last function of every program, which makes one number of a list.
        /// </summary>
        /// <returns>Function.</returns>
        public static CodeBugPart Last()
        {
            return new CodeBugPart("weigh", "returns the sum of all values, each times its place in `xs`, counting from 1.", """
                def weigh(xs):
                    total = 0
                    for i in range(len(xs)):
                        total += (i + 1) * xs[i]
                    return total
                """, new string[] { "(i + 1) * xs[i]", "i * xs[i]", CodeBugCategories.OffByOne });
        }

        private static string Fill(string source, string name, int value)
        {
            return source.Replace(name, CodeText.I(value), StringComparison.Ordinal);
        }
    }
}

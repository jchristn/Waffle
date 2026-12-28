namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Hashing;

    /// <summary>
    /// The longer programs of code.trace, levels 2 to 5: a list of instructions with jumps that a loop carries out, a waiting line that is
    /// served in turns, and a function that calls itself. They print two results and the number of rounds, which grows with the level.
    /// </summary>
    public static class CodeTraceRuns
    {
        /// <summary>
        /// Shape ids.
        /// </summary>
        public static readonly IReadOnlyList<string> Shapes = new List<string> { "machine", "turns", "splits" };

        // Fewest and most rounds of the levels 2 to 5.
        private static readonly int[][] _Rounds = new int[][] { new int[] { 8, 12 }, new int[] { 15, 21 }, new int[] { 26, 34 }, new int[] { 40, 52 } };

        /// <summary>
        /// A seeded program.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="language">Language.</param>
        /// <param name="level">Level, 2 to 5. Clamped.</param>
        /// <param name="shape">Index into Shapes. Clamped.</param>
        /// <returns>Program with what it prints and what a misreading prints.</returns>
        public static CodeSnippet Build(SeededRandom random, CodeLanguageEnum language, int level, int shape)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.Defined(language, nameof(language));
            level = Math.Clamp(level, 2, 5);
            shape = Math.Clamp(shape, 0, Shapes.Count - 1);
            int[] rounds = _Rounds[level - 2];
            for (int attempt = 0; attempt < 20000; attempt++)
            {
                SketchEdit slip;
                SketchProgram program = shape == 0 ? Machine(random, level, out slip) : shape == 1 ? Turns(random, level, out slip) : Splits(random, level, out slip);
                string? output = Run(program);
                if (output == null || output.Length > 24) continue;
                int count = Int32.Parse(output.Split('-')[^1], System.Globalization.CultureInfo.InvariantCulture);
                if (count < rounds[0] || count > rounds[1]) continue;
                string? misread = Run(program.With(slip));
                if (misread == null || misread == output) continue;
                CodeSnippet ret = new CodeSnippet { Shape = Shapes[shape], Language = language, Output = output, Misread = misread };
                ret.Lines.AddRange(program.Listing(language).Lines);
                ret.Lines.Add("");
                ret.Lines.Add(language == CodeLanguageEnum.Python ? "print(main())" : "console.log(main());");
                return ret;
            }
            throw new InvalidOperationException("code.trace: no program found for level " + level + ".");
        }

        private static string? Run(SketchProgram program)
        {
            try
            {
                return program.Run("main") as string;
            }
            catch (SketchException)
            {
                return null;
            }
        }

        private static SketchProgram Machine(SeededRandom random, int level, out SketchEdit slip)
        {
            List<string> code = new List<string>();
            int loops = level < 4 ? 1 : 2;
            for (int l = 0; l < loops; l++)
            {
                code.Add("[\"set\", " + random.Range(1, 6) + "]");
                int top = code.Count;
                int body = random.Range(3, 5);
                for (int i = 0; i < body; i++)
                {
                    int kind = i == 1 ? 3 : random.Next(4);
                    code.Add(kind == 0 ? "[\"add\", " + random.Range(2, 9) + "]" : kind == 1 ? "[\"swap\", " + random.Range(1, 6) + "]" : kind == 2 ? "[\"wrap\", " + random.Range(11, 29) + "]" : "[\"skip\", " + random.Range(2, 4) + "]");
                }
                code.Add("[\"back\", " + top + "]");
            }
            string source = """
                def run(code, a, b):
                    at = 0
                    left = 0
                    rounds = 0
                    while at < len(code):
                        name = code[at][0]
                        value = code[at][1]
                        at += 1
                        rounds += 1
                        if name == "set":
                            left = value
                        if name == "add":
                            a += value + b
                        if name == "swap":
                            old = a
                            a = b + value
                            b = old
                        if name == "wrap":
                            a = a % value
                        if name == "skip" and a % value == 0:
                            at += 1
                        if name == "back" and left > 0:
                            left = left - 1
                            at = value
                    return str(a) + "-" + str(b) + "-" + str(rounds)


                def main():
                    code = [CODE]
                    return run(code, FIRST, SECOND)
                """;
            SketchProgram ret = SketchProgram.FromText(source.Replace("CODE", String.Join(", ", code), StringComparison.Ordinal).Replace("FIRST", CodeText.I(random.Range(2, 9)), StringComparison.Ordinal).Replace("SECOND", CodeText.I(random.Range(1, 9)), StringComparison.Ordinal));
            slip = Slip(ret, "if name == \"back\"", "if name == \"back\" and left > 1:");
            return ret;
        }

        private static SketchProgram Turns(SeededRandom random, int level, out SketchEdit slip)
        {
            int jobs = 2 + level;
            string source = """
                def serve(line, size):
                    at = 0
                    clock = 0
                    score = 0
                    while at < len(line):
                        number = line[at][0]
                        need = line[at][1]
                        at += 1
                        used = min(need, size)
                        clock += used
                        if need > used:
                            line.append([number, need - used])
                        else:
                            score += number * clock
                        if clock % EVERY == 0:
                            size = size % MOST + 1
                    return str(score) + "-" + str(size) + "-" + str(at)


                def main():
                    line = [JOBS]
                    return serve(line, SIZE)
                """;
            List<string> line = Enumerable.Range(1, jobs).Select(n => "[" + CodeText.I(n) + ", " + CodeText.I(random.Range(2, 6 + 4 * level)) + "]").ToList();
            SketchProgram ret = SketchProgram.FromText(source.Replace("EVERY", CodeText.I(random.Range(2, 4)), StringComparison.Ordinal).Replace("MOST", CodeText.I(random.Range(3, 6)), StringComparison.Ordinal)
                .Replace("JOBS", String.Join(", ", random.Shuffle(line)), StringComparison.Ordinal).Replace("SIZE", CodeText.I(random.Range(2, 5)), StringComparison.Ordinal));
            slip = Slip(ret, "size = size %", "size = size + 0");
            return ret;
        }

        private static SketchProgram Splits(SeededRandom random, int level, out SketchEdit slip)
        {
            string source = """
                def split(n, k, calls):
                    calls.append(n)
                    if n <= k:
                        return n + k
                    left = split(n // 2, k + 1, calls)
                    right = split(n - n // 2 - DROP, k, calls)
                    if left % 2 == right % 2:
                        return left + right
                    if left > right:
                        return left - right + len(calls)
                    return right * 2 - left


                def main():
                    calls = []
                    first = split(FIRST, LIMIT, calls)
                    second = split(SECOND, LIMIT, calls)
                    return str(first) + "-" + str(second) + "-" + str(len(calls))
                """;
            int most = new int[] { 24, 40, 70, 110 }[level - 2];
            SketchProgram ret = SketchProgram.FromText(source.Replace("DROP", CodeText.I(random.Range(1, 2)), StringComparison.Ordinal).Replace("FIRST", CodeText.I(random.Range(9, most)), StringComparison.Ordinal)
                .Replace("SECOND", CodeText.I(random.Range(9, most)), StringComparison.Ordinal).Replace("LIMIT", CodeText.I(random.Range(1, 3)), StringComparison.Ordinal));
            slip = Slip(ret, "return left - right", "return left - right");
            return ret;
        }

        private static SketchEdit Slip(SketchProgram program, string line, string text)
        {
            return new SketchEdit(program.Lines.ToList().FindIndex(l => l.TrimStart().StartsWith(line, StringComparison.Ordinal)) + 1, text);
        }
    }
}

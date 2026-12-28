namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Hashing;

    /// <summary>
    /// The harder functions of code.complexity, levels 2 to 5: loops whose length depends on the loop around them, loops that look nested
    /// but add up to less, calls of the function itself, and functions that call one another. Each returns how often its marked line
    /// ran, so the count comes from running it.
    /// </summary>
    public static class CodeComplexityChains
    {
        // Level, id, class, usual wrong guess, smallest and largest n, and the source. |A| is a number from 2 to 4, or 3 to 6 for |B|.
        private static readonly string[][] _Shapes = new string[][]
        {
            new string[] { "2", "rest", "n^2", "n", "10", "30", "def MAIN(n):\n    total = 0\n    for i in range(n):\n        if i % |A| == 0:\n            for j in range(i, n):\n                total += 1  # here\n    return total" },
            new string[] { "2", "digits", "n log n", "n^2", "10", "30", "def MAIN(n):\n    total = 0\n    for i in range(n):\n        left = i\n        while left > 0:\n            left = left // |A|\n            total += 1  # here\n    return total" },
            new string[] { "2", "skip", "n", "n^2", "20", "60", "def MAIN(n):\n    total = 0\n    at = 0\n    while at < n:\n        for j in range(|B|):\n            total += 1  # here\n        at += |A|\n    return total" },
            new string[] { "3", "shrink", "n", "n log n", "20", "90", "def MAIN(n):\n    total = 0\n    size = n\n    while size > 0:\n        for i in range(size):\n            total += 1  # here\n        size = size // |A|\n    return total" },
            new string[] { "3", "strides", "n log n", "n^2", "12", "30", "def MAIN(n):\n    total = 0\n    for i in range(1, n + 1):\n        at = i\n        while at <= n:\n            total += 1  # here\n            at += i\n    return total" },
            new string[] { "3", "window", "n", "n^2", "15", "50", "def MAIN(n):\n    total = 0\n    for i in range(n):\n        for j in range(i, min(i + |B|, n)):\n            total += 1  # here\n    return total" },
            new string[] { "3", "helper", "n log n", "n", "10", "30", "def HELP(m):\n    steps = 0\n    while m > 1:\n        m = m // |A|\n        steps += 1  # here\n    return steps\n\n\ndef MAIN(n):\n    total = 0\n    for i in range(n):\n        total += HELP(i)\n    return total" },
            new string[] { "4", "root", "n", "n^2", "30", "150", "def MAIN(n):\n    total = 0\n    i = 1\n    while i * i <= n:\n        for j in range(i):\n            total += 1  # here\n        i += 1\n    return total" },
            new string[] { "4", "halves", "n", "n log n", "10", "60", "def MAIN(n):\n    total = 1  # here\n    if n > |A|:\n        total += MAIN(n // 2)\n        total += MAIN(n // 2)\n    return total" },
            new string[] { "4", "sorted", "n log n", "n^2", "10", "50", "def MAIN(n):\n    total = 0\n    for i in range(n):\n        total += 1  # here\n    if n > 1:\n        total += MAIN(n // 2)\n        total += MAIN(n // 2)\n    return total" },
            new string[] { "4", "single", "n", "n log n", "20", "90", "def MAIN(n):\n    total = 0\n    for i in range(n):\n        total += 1  # here\n    if n > |A|:\n        total += MAIN(n // 2)\n    return total" },
            new string[] { "4", "marks", "n", "n^2", "20", "120", "def MAIN(n):\n    total = 0\n    mark = 1\n    for i in range(1, n + 1):\n        if i == mark:\n            for j in range(i):\n                total += 1  # here\n            mark = mark * 2\n    return total" },
            new string[] { "5", "shrinkStrides", "n log n", "n^2", "10", "26", "def HELP(m):\n    total = 0\n    for i in range(1, m + 1):\n        at = i\n        while at <= m:\n            total += 1  # here\n            at += i\n    return total\n\n\ndef MAIN(n):\n    total = 0\n    while n > 0:\n        total += HELP(n)\n        n = n // 2\n    return total" },
            new string[] { "5", "someShrink", "n^2", "n log n", "8", "20", "def HELP(m):\n    total = 0\n    while m > 0:\n        for i in range(m):\n            total += 1  # here\n        m = m // |A|\n    return total\n\n\ndef MAIN(n):\n    total = 0\n    for i in range(n):\n        if i % |A| == 0:\n            total += HELP(n)\n    return total" },
            new string[] { "5", "allMarks", "n^2", "n^3", "8", "18", "def HELP(m):\n    total = 0\n    mark = 1\n    for i in range(1, m + 1):\n        if i == mark:\n            for j in range(i):\n                total += 1  # here\n            mark = mark * 2\n    return total\n\n\ndef MAIN(n):\n    total = 0\n    for i in range(n):\n        total += HELP(i)\n    return total" },
            new string[] { "5", "halvesShrink", "n log n", "n^2", "8", "40", "def HELP(m):\n    total = 0\n    while m > 0:\n        for i in range(m):\n            total += 1  # here\n        m = m // 2\n    return total\n\n\ndef MAIN(n):\n    total = HELP(n)\n    if n > 1:\n        total += MAIN(n // 2)\n        total += MAIN(n // 2)\n    return total" },
            new string[] { "5", "third", "n^3", "n^2", "9", "15", "def HELP(m):\n    total = 0\n    for i in range(m):\n        if i % |A| == 0:\n            for j in range(i):\n                total += 1  # here\n    return total\n\n\ndef MAIN(n):\n    total = 0\n    for i in range(n):\n        total += HELP(i)\n    return total" },
            new string[] { "5", "marksShrink", "n", "n log n", "20", "70", "def HELP(m):\n    total = 0\n    while m > 0:\n        for i in range(m):\n            total += 1  # here\n        m = m // 2\n    return total\n\n\ndef MAIN(n):\n    total = 0\n    mark = 1\n    for i in range(1, n + 1):\n        if i == mark:\n            total += HELP(i)\n            mark = mark * 2\n    return total" }
        };

        private static readonly string[] _Main = new string[] { "work", "process", "crunch", "tally", "measure", "scan", "sweep", "count_steps", "churn", "evaluate", "probe", "run_job" };
        private static readonly string[] _Help = new string[] { "part", "inner_pass", "one_block", "piece", "section", "detail" };

        /// <summary>
        /// Shape ids of a level.
        /// </summary>
        /// <param name="level">Level, 2 to 5. Clamped.</param>
        /// <returns>Ids.</returns>
        public static List<string> Shapes(int level)
        {
            return Of(Math.Clamp(level, 2, 5)).Select(s => s[1]).ToList();
        }

        /// <summary>
        /// A seeded function.
        /// </summary>
        /// <param name="random">Seeded random. Not null.</param>
        /// <param name="language">Language.</param>
        /// <param name="level">Level, 2 to 5. Clamped.</param>
        /// <param name="shape">Index into the shapes of the level. Clamped.</param>
        /// <returns>Function with its class and the count of the call.</returns>
        public static ComplexityProgram Build(SeededRandom random, CodeLanguageEnum language, int level, int shape)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.Defined(language, nameof(language));
            List<string[]> shapes = Of(Math.Clamp(level, 2, 5));
            string[] s = shapes[Math.Clamp(shape, 0, shapes.Count - 1)];
            string main = random.Pick(_Main);
            string source = s[6].Replace("MAIN", main, StringComparison.Ordinal).Replace("HELP", random.Pick(_Help), StringComparison.Ordinal)
                .Replace("|A|", CodeText.I(random.Range(2, 4)), StringComparison.Ordinal).Replace("|B|", CodeText.I(random.Range(3, 6)), StringComparison.Ordinal);
            int marked = source.Split('\n').ToList().FindIndex(l => l.EndsWith("  # here", StringComparison.Ordinal)) + 1;
            SketchProgram program = SketchProgram.FromText(source.Replace("  # here", "", StringComparison.Ordinal));
            int n = random.Range(Int32.Parse(s[4], System.Globalization.CultureInfo.InvariantCulture), Int32.Parse(s[5], System.Globalization.CultureInfo.InvariantCulture));
            SketchListing listing = program.Listing(language);
            ComplexityProgram ret = new ComplexityProgram { Language = language, Shape = s[1], Class = s[2], Naive = s[3], Call = CodeText.Identifier(language, main) + "(" + CodeText.I(n) + ")" };
            ret.Lines.AddRange(listing.Lines);
            ret.Lines[listing.LineOf(marked) - 1] += language == CodeLanguageEnum.Python ? "  # here" : " // here";
            ret.Count = program.Number(main, (long)n) ?? throw new InvalidOperationException("code.complexity: " + s[1] + " does not run.");
            return ret;
        }

        private static List<string[]> Of(int level)
        {
            string wanted = CodeText.I(Math.Clamp(level, 2, 5));
            return _Shapes.Where(s => s[0] == wanted).ToList();
        }
    }
}

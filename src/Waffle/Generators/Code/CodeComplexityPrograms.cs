namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The function shapes of code.complexity. Each writes a function of n in Python or JavaScript with one line
    /// marked "here", and computes how many times that line runs by simulating the same loops in C#.
    /// </summary>
    public static class CodeComplexityPrograms
    {
        /// <summary>
        /// Number of shapes.
        /// </summary>
        public const int ShapeCount = 13;

        private static readonly IReadOnlyList<string> _Names = new List<string>
        {
            "work", "process", "crunch", "tally", "measure", "scan", "walk", "sweep", "count_steps", "accumulate", "churn",
            "evaluate", "probe", "visit", "build_total", "run_job", "step_through", "fold_up"
        };

        /// <summary>
        /// A seeded function of a random shape.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="language">Language.</param>
        /// <returns>Function.</returns>
        public static ComplexityProgram Random(SeededRandom random, CodeLanguageEnum language)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.Defined(language, nameof(language));
            return Build(random, language, random.Next(ShapeCount));
        }

        /// <summary>
        /// A seeded function of one shape.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="lang">Language.</param>
        /// <param name="shape">Shape index, 0 to ShapeCount - 1. Clamped.</param>
        /// <returns>Function.</returns>
        public static ComplexityProgram Build(SeededRandom random, CodeLanguageEnum lang, int shape)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.Defined(lang, nameof(lang));
            shape = Math.Clamp(shape, 0, ShapeCount - 1);
            string name = CodeText.Identifier(lang, random.Pick(_Names));
            bool py = lang == CodeLanguageEnum.Python;
            ComplexityProgram p = new ComplexityProgram { Language = lang };
            List<string> l = p.Lines;
            string h = py ? "  # here" : " // here";
            string open = py ? "def " + name + "(n):" : "function " + name + "(n) {";
            string total0 = py ? "    total = 0" : "  let total = 0;";
            string ret = py ? "    return total" : "  return total;";
            int n;
            switch (shape)
            {
                case 0:
                    {
                        int k = random.Range(3, 60);
                        n = random.Range(5, 30);
                        Set(p, "constLoop", "1", "n");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    for i in range(" + k + "):" : "  for (let i = 0; i < " + k + "; i++) {");
                        l.Add(py ? "        total += i * n" + h : "    total += i * n;" + h);
                        Close(l, py, 1);
                        l.Add(ret);
                        p.Count = k;
                        break;
                    }
                case 1:
                    {
                        int b = random.Range(2, 4);
                        n = random.Range(10, 1000);
                        Set(p, "doubling", "log n", "n");
                        l.Add(open);
                        l.Add(py ? "    steps = 0" : "  let steps = 0;");
                        l.Add(py ? "    i = 1" : "  let i = 1;");
                        l.Add(py ? "    while i < n:" : "  while (i < n) {");
                        l.Add(py ? "        i *= " + b : "    i *= " + b + ";");
                        l.Add(py ? "        steps += 1" + h : "    steps += 1;" + h);
                        Close(l, py, 1);
                        l.Add(py ? "    return steps" : "  return steps;");
                        long c = 0;
                        for (long i = 1; i < n; i *= b) c++;
                        p.Count = c;
                        break;
                    }
                case 2:
                    {
                        int b = random.Range(2, 4);
                        n = random.Range(10, 1000);
                        Set(p, "halving", "log n", "n");
                        l.Add(open);
                        l.Add(py ? "    steps = 0" : "  let steps = 0;");
                        l.Add(py ? "    while n > 1:" : "  while (n > 1) {");
                        l.Add(py ? "        n //= " + b : "    n = Math.floor(n / " + b + ");");
                        l.Add(py ? "        steps += 1" + h : "    steps += 1;" + h);
                        Close(l, py, 1);
                        l.Add(py ? "    return steps" : "  return steps;");
                        long c = 0;
                        for (long x = n; x > 1; x /= b) c++;
                        p.Count = c;
                        break;
                    }
                case 3:
                    {
                        int k = random.Range(2, 12);
                        n = random.Range(5, 40);
                        Set(p, "fixedInner", "n", "n^2");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    for i in range(n):" : "  for (let i = 0; i < n; i++) {");
                        l.Add(py ? "        for j in range(" + k + "):" : "    for (let j = 0; j < " + k + "; j++) {");
                        l.Add(py ? "            total += i + j" + h : "      total += i + j;" + h);
                        Close(l, py, 2);
                        Close(l, py, 1);
                        l.Add(ret);
                        p.Count = (long)n * k;
                        break;
                    }
                case 4:
                    {
                        int m = random.Range(2, 9);
                        n = random.Range(5, 40);
                        Set(p, "sequential", "n", "n^2");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    for i in range(n):" : "  for (let i = 0; i < n; i++) {");
                        l.Add(py ? "        total += i" : "    total += i;");
                        Close(l, py, 1);
                        l.Add(py ? "    for j in range(n):" : "  for (let j = 0; j < n; j++) {");
                        l.Add(py ? "        total -= j % " + m + h : "    total -= j % " + m + ";" + h);
                        Close(l, py, 1);
                        l.Add(ret);
                        p.Count = n;
                        break;
                    }
                case 5:
                    {
                        n = random.Range(5, 64);
                        int b = random.Range(2, 3);
                        Set(p, "geometric", "n", "n log n");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    k = n" : "  let k = n;");
                        l.Add(py ? "    while k > 0:" : "  while (k > 0) {");
                        l.Add(py ? "        for i in range(k):" : "    for (let i = 0; i < k; i++) {");
                        l.Add(py ? "            total += 1" + h : "      total += 1;" + h);
                        Close(l, py, 2);
                        l.Add(py ? "        k //= " + b : "    k = Math.floor(k / " + b + ");");
                        Close(l, py, 1);
                        l.Add(ret);
                        long c = 0;
                        for (long k = n; k > 0; k /= b) c += k;
                        p.Count = c;
                        break;
                    }
                case 6:
                    {
                        int a = random.Range(2, 3);
                        n = random.Range(4, 20);
                        Set(p, "memo", "n", "2^n");
                        string calls = a == 2 ? name + "(n - 1, memo) + " + name + "(n - 2, memo)" : name + "(n - 1, memo) + " + name + "(n - 2, memo) + " + name + "(n - 3, memo)";
                        if (py)
                        {
                            l.Add("def " + name + "(n, memo):");
                            l.Add("    if n < " + a + ":" + h);
                            l.Add("        return n");
                            l.Add("    if n in memo:");
                            l.Add("        return memo[n]");
                            l.Add("    memo[n] = " + calls);
                            l.Add("    return memo[n]");
                        }
                        else
                        {
                            l.Add("function " + name + "(n, memo) {");
                            l.Add("  if (n < " + a + ") {" + h);
                            l.Add("    return n;");
                            l.Add("  }");
                            l.Add("  if (memo.has(n)) {");
                            l.Add("    return memo.get(n);");
                            l.Add("  }");
                            l.Add("  memo.set(n, " + calls + ");");
                            l.Add("  return memo.get(n);");
                            l.Add("}");
                        }
                        HashSet<long> memo = new HashSet<long>();
                        p.Count = MemoCalls(n, a, memo);
                        p.Call = name + "(" + n + ", " + (py ? "{}" : "new Map()") + ")";
                        p.Shape = "memo";
                        return p;
                    }
                case 7:
                    {
                        int b = random.Range(2, 3);
                        n = random.Range(4, 20);
                        Set(p, "innerDoubling", "n log n", "n^2");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    for i in range(n):" : "  for (let i = 0; i < n; i++) {");
                        l.Add(py ? "        j = 1" : "    let j = 1;");
                        l.Add(py ? "        while j < n:" : "    while (j < n) {");
                        l.Add(py ? "            j *= " + b : "      j *= " + b + ";");
                        l.Add(py ? "            total += 1" + h : "      total += 1;" + h);
                        Close(l, py, 2);
                        Close(l, py, 1);
                        l.Add(ret);
                        long inner = 0;
                        for (long j = 1; j < n; j *= b) inner++;
                        p.Count = n * inner;
                        break;
                    }
                case 8:
                    {
                        int b = random.Range(2, 3);
                        n = random.Range(4, 20);
                        Set(p, "outerHalving", "n log n", "n");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    k = n" : "  let k = n;");
                        l.Add(py ? "    while k > 1:" : "  while (k > 1) {");
                        l.Add(py ? "        for i in range(n):" : "    for (let i = 0; i < n; i++) {");
                        l.Add(py ? "            total += i" + h : "      total += i;" + h);
                        Close(l, py, 2);
                        l.Add(py ? "        k //= " + b : "    k = Math.floor(k / " + b + ");");
                        Close(l, py, 1);
                        l.Add(ret);
                        long outer = 0;
                        for (long k = n; k > 1; k /= b) outer++;
                        p.Count = n * outer;
                        break;
                    }
                case 9:
                    {
                        n = random.Range(4, 16);
                        Set(p, "triangle", "n^2", "n log n");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    for i in range(n):" : "  for (let i = 0; i < n; i++) {");
                        l.Add(py ? "        for j in range(i):" : "    for (let j = 0; j < i; j++) {");
                        l.Add(py ? "            total += j" + h : "      total += j;" + h);
                        Close(l, py, 2);
                        Close(l, py, 1);
                        l.Add(ret);
                        p.Count = (long)n * (n - 1) / 2;
                        break;
                    }
                case 10:
                    {
                        int step = random.Range(1, 4);
                        n = random.Range(4, 16);
                        Set(p, "squareLoop", "n^2", "n");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    i = 0" : "  let i = 0;");
                        l.Add(py ? "    while i < n * n:" : "  while (i < n * n) {");
                        l.Add(py ? "        total += 1" + h : "    total += 1;" + h);
                        l.Add(py ? "        i += " + step : "    i += " + step + ";");
                        Close(l, py, 1);
                        l.Add(ret);
                        long c = 0;
                        for (long i = 0; i < (long)n * n; i += step) c++;
                        p.Count = c;
                        break;
                    }
                case 11:
                    {
                        n = random.Range(3, 9);
                        Set(p, "cubic", "n^3", "n^2");
                        l.Add(open);
                        l.Add(total0);
                        l.Add(py ? "    for i in range(n):" : "  for (let i = 0; i < n; i++) {");
                        l.Add(py ? "        for j in range(n):" : "    for (let j = 0; j < n; j++) {");
                        l.Add(py ? "            for k in range(j, n):" : "      for (let k = j; k < n; k++) {");
                        l.Add(py ? "                total += 1" + h : "        total += 1;" + h);
                        Close(l, py, 3);
                        Close(l, py, 2);
                        Close(l, py, 1);
                        l.Add(ret);
                        long c = 0;
                        for (int i = 0; i < n; i++)
                            for (int j = 0; j < n; j++)
                                c += n - j;
                        p.Count = c;
                        break;
                    }
                default:
                    {
                        int d = random.Range(1, 2);
                        n = random.Range(4, 12);
                        Set(p, "exponential", "2^n", "n");
                        l.Add(open);
                        l.Add(py ? "    if n <= 1:" + h : "  if (n <= 1) {" + h);
                        l.Add(py ? "        return 1" : "    return 1;");
                        Close(l, py, 1);
                        l.Add(py ? "    return " + name + "(n - 1) + " + name + "(n - " + d + ")" : "  return " + name + "(n - 1) + " + name + "(n - " + d + ");");
                        p.Count = ExpCalls(n, d);
                        break;
                    }
            }
            Close(l, py, 0);
            p.Call = name + "(" + n + ")";
            return p;
        }

        private static void Set(ComplexityProgram p, string shape, string cls, string naive)
        {
            p.Shape = shape;
            p.Class = cls;
            p.Naive = naive;
        }

        private static void Close(List<string> lines, bool python, int depth)
        {
            if (!python) lines.Add(new string(' ', depth * 2) + "}");
        }

        private static long MemoCalls(long n, int arity, HashSet<long> memo)
        {
            long calls = 1;
            if (n < arity) return calls;
            if (memo.Contains(n)) return calls;
            for (int k = 1; k <= arity; k++) calls += MemoCalls(n - k, arity, memo);
            memo.Add(n);
            return calls;
        }

        private static long ExpCalls(long n, int d)
        {
            if (n <= 1) return 1;
            return 1 + ExpCalls(n - 1, d) + ExpCalls(n - d, d);
        }
    }
}

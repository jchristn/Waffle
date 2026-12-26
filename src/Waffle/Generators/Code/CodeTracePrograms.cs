namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Hashing;

    /// <summary>
    /// The program shapes of code.trace. Each shape writes the same program in Python or JavaScript and computes
    /// what it prints with a small C# model of that program (not an interpreter of the text). Every shape keeps to
    /// semantics the two languages share: no negative operands to % or integer division, string slices with
    /// non-negative indices, integers far below 2^53, and output that is a plain integer or a lowercase string.
    /// </summary>
    public static class CodeTracePrograms
    {
        /// <summary>
        /// Shape ids, in the order Random picks them.
        /// </summary>
        public static readonly IReadOnlyList<string> Shapes = new List<string>
        {
            "loopMod", "digits", "slice", "counts", "calls", "pairs", "rotate", "filter"
        };

        private const int _MaxLoop = 10000;

        private static readonly IReadOnlyList<string> _Accumulators = new List<string> { "total", "acc", "score", "tally", "result", "value", "level", "points" };
        private static readonly IReadOnlyList<string> _Counters = new List<string> { "count", "hits", "matches", "found", "pairs", "seen" };
        private static readonly IReadOnlyList<string> _Lists = new List<string> { "items", "queue", "ring", "cards", "slots", "seats" };
        private static readonly IReadOnlyList<string> _Outer = new List<string> { "scale", "grow", "bump", "lift", "stretch", "boost" };
        private static readonly IReadOnlyList<string> _Inner = new List<string> { "halve", "fold", "trim", "shrink", "settle", "squash" };

        /// <summary>
        /// Lowercase words for the slice shape.
        /// </summary>
        public static readonly IReadOnlyList<string> Words = new List<string>
        {
            "lanterns", "orchestra", "tangerine", "whirlpool", "marigold", "seashore", "buttercup", "evergreen", "honeycomb",
            "labyrinth", "nightfall", "porcelain", "quicksand", "rainstorm", "sandpiper", "teardrop", "undertow", "velveteen",
            "windmill", "yardstick", "almanac", "blueprint", "carousel", "dandelion", "earthquake", "firework", "gingerbread",
            "hourglass", "iceberg", "jellyfish", "keystone", "limestone", "moonbeam", "notebook", "outpost", "paperweight",
            "riverbank", "snowflake", "thunderbolt", "uplifting", "waterfall", "zeppelin", "abacus", "bookshelf", "cinnamon"
        };

        /// <summary>
        /// A seeded program: a random shape, language and parameters, retried until the program is between 6 and
        /// 15 lines and its misreading prints something different.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="language">Language.</param>
        /// <returns>Program.</returns>
        public static CodeSnippet Random(SeededRandom random, CodeLanguageEnum language)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.Defined(language, nameof(language));
            for (int attempt = 0; attempt < 500; attempt++)
            {
                CodeSnippet? s = RandomShape(random, language, random.Next(Shapes.Count));
                if (s != null && Valid(s)) return s;
            }
            throw new InvalidOperationException("code.trace: no valid program found.");
        }

        /// <summary>
        /// A seeded program of one shape, or null when the drawn parameters do not give a valid program.
        /// </summary>
        /// <param name="random">Seeded random.</param>
        /// <param name="language">Language.</param>
        /// <param name="shape">Index into Shapes. Clamped.</param>
        /// <returns>Program or null.</returns>
        public static CodeSnippet? RandomShape(SeededRandom random, CodeLanguageEnum language, int shape)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.Defined(language, nameof(language));
            shape = Math.Clamp(shape, 0, Shapes.Count - 1);
            switch (shape)
            {
                case 0:
                    {
                        int a = random.Range(0, 6);
                        int m = random.Range(2, 5);
                        return LoopMod(language, random.Pick(_Accumulators), random.Range(0, 20), a, a + random.Range(5, 11), m, random.Range(0, m - 1), random.Range(1, 9), random.Range(1, 3));
                    }
                case 1:
                    return Digits(language, random.Pick(_Accumulators), random.Range(100, 99999), random.Range(2, 10), random.Next(3));
                case 2:
                    {
                        string w = random.Pick(Words);
                        int a = random.Range(0, 3);
                        int b = random.Range(a + 2, Math.Min(a + 5, w.Length - 1));
                        return Slice(language, w, a, b, random.Range(2, w.Length - 2), random.Next(2) == 0);
                    }
                case 3:
                    {
                        List<char> alphabet = random.Sample("abcdefghijklmnoprstuw".ToList(), random.Range(3, 5));
                        StringBuilder sb = new StringBuilder();
                        int len = random.Range(8, 13);
                        for (int i = 0; i < len; i++) sb.Append(random.Pick(alphabet));
                        return Counts(language, sb.ToString(), random.Range(2, 9));
                    }
                case 4:
                    return Calls(language, random.Pick(_Outer), random.Pick(_Inner), random.Range(2, 5), random.Range(1, 9), random.Range(1, 9), random.Range(3, 60), random.Next(3));
                case 5:
                    {
                        int m = random.Range(2, 7);
                        return Pairs(language, random.Pick(_Counters), random.Range(4, 11), m, random.Range(0, m - 1), random.Next(2) == 0);
                    }
                case 6:
                    {
                        int len = random.Range(5, 8);
                        List<long> items = new List<long>();
                        while (items.Count < len)
                        {
                            long v = random.Range(1, 40);
                            if (!items.Contains(v)) items.Add(v);
                        }
                        return Rotate(language, random.Pick(_Lists), items, random.Range(1, len + 3), random.Range(0, len - 2));
                    }
                default:
                    {
                        int len = random.Range(6, 8);
                        List<long> nums = new List<long>();
                        for (int i = 0; i < len; i++) nums.Add(random.Range(1, 60));
                        return Filter(language, nums, random.Range(2, 6), random.Range(20, 45), random.Next(2) == 0);
                    }
            }
        }

        /// <summary>
        /// True when a program is 6 to 15 lines, prints something, and its misreading prints something else.
        /// </summary>
        /// <param name="s">Program.</param>
        /// <returns>True when valid.</returns>
        public static bool Valid(CodeSnippet s)
        {
            ArgumentNullException.ThrowIfNull(s);
            return s.Lines.Count >= 6 && s.Lines.Count <= 15 && s.Output.Length > 0 && s.Misread.Length > 0 && !String.Equals(s.Output, s.Misread, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// loopMod: a counted loop whose body adds i (times a multiplier) when i % m == r and a constant otherwise.
        /// The misreading includes the loop's end bound.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="v">Accumulator name.</param>
        /// <param name="start">Initial value. Any value is valid.</param>
        /// <param name="a">First i. Any value is valid.</param>
        /// <param name="b">End bound (exclusive). From the first i to 10,000 above it.</param>
        /// <param name="m">Modulus. At least 1.</param>
        /// <param name="r">Remainder that takes the first branch. Any value is valid.</param>
        /// <param name="k">Constant of the else branch. Any value is valid.</param>
        /// <param name="mul">Multiplier of i. Any value is valid.</param>
        /// <returns>Program.</returns>
        public static CodeSnippet LoopMod(CodeLanguageEnum lang, string v, int start, int a, int b, int m, int r, int k, int mul)
        {
            ArgumentNullException.ThrowIfNull(v);
            Guard.Defined(lang, nameof(lang));
            Guard.Range(b, a, a + (long)_MaxLoop, nameof(b));
            ArgumentOutOfRangeException.ThrowIfLessThan(m, 1);
            string term = mul == 1 ? "i" : "i * " + mul;
            CodeSnippet s = New("loopMod", lang);
            if (lang == CodeLanguageEnum.Python)
            {
                s.Lines.Add(v + " = " + start);
                s.Lines.Add("for i in range(" + a + ", " + b + "):");
                s.Lines.Add("    if i % " + m + " == " + r + ":");
                s.Lines.Add("        " + v + " += " + term);
                s.Lines.Add("    else:");
                s.Lines.Add("        " + v + " += " + k);
                s.Lines.Add("print(" + v + ")");
            }
            else
            {
                s.Lines.Add("let " + v + " = " + start + ";");
                s.Lines.Add("for (let i = " + a + "; i < " + b + "; i++) {");
                s.Lines.Add("  if (i % " + m + " === " + r + ") {");
                s.Lines.Add("    " + v + " += " + term + ";");
                s.Lines.Add("  } else {");
                s.Lines.Add("    " + v + " += " + k + ";");
                s.Lines.Add("  }");
                s.Lines.Add("}");
                s.Lines.Add("console.log(" + v + ");");
            }
            s.Output = CodeText.I(LoopModValue(start, a, b, m, r, k, mul));
            s.Misread = CodeText.I(LoopModValue(start, a, b + 1, m, r, k, mul));
            return s;
        }

        /// <summary>
        /// digits: a while loop that takes digits in a base with % and integer division and sums them (mode 0),
        /// keeps the largest (mode 1) or writes them in reverse as a decimal number (mode 2). The misreading stops
        /// one digit early.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="acc">Accumulator name.</param>
        /// <param name="n">Starting number. At least 0.</param>
        /// <param name="b">Base. At least 2.</param>
        /// <param name="mode">0 sum, 1 max, 2 reverse.</param>
        /// <returns>Program, or null when the reverse would exceed safe integers.</returns>
        public static CodeSnippet? Digits(CodeLanguageEnum lang, string acc, long n, int b, int mode)
        {
            ArgumentNullException.ThrowIfNull(acc);
            Guard.Defined(lang, nameof(lang));
            ArgumentOutOfRangeException.ThrowIfNegative(n);
            ArgumentOutOfRangeException.ThrowIfLessThan(b, 2);
            Guard.Range(mode, 0, 2, nameof(mode));
            CodeSnippet s = New("digits", lang);
            bool py = lang == CodeLanguageEnum.Python;
            s.Lines.Add(py ? "n = " + n : "let n = " + n + ";");
            s.Lines.Add(py ? acc + " = 0" : "let " + acc + " = 0;");
            s.Lines.Add(py ? "while n > 0:" : "while (n > 0) {");
            s.Lines.Add(py ? "    digit = n % " + b : "  const digit = n % " + b + ";");
            if (mode == 0) s.Lines.Add(py ? "    " + acc + " += digit" : "  " + acc + " += digit;");
            else if (mode == 1)
            {
                s.Lines.Add(py ? "    if digit > " + acc + ":" : "  if (digit > " + acc + ") {");
                s.Lines.Add(py ? "        " + acc + " = digit" : "    " + acc + " = digit;");
                if (!py) s.Lines.Add("  }");
            }
            else s.Lines.Add(py ? "    " + acc + " = " + acc + " * 10 + digit" : "  " + acc + " = " + acc + " * 10 + digit;");
            s.Lines.Add(py ? "    n = n // " + b : "  n = Math.floor(n / " + b + ");");
            if (!py) s.Lines.Add("}");
            s.Lines.Add(py ? "print(" + acc + ")" : "console.log(" + acc + ");");
            List<long> digits = new List<long>();
            for (long x = n; x > 0; x = CodeText.FloorDiv(x, b)) digits.Add(x % b);
            long full = DigitsFold(digits, mode);
            long early = DigitsFold(digits.Take(digits.Count - 1).ToList(), mode);
            if (full > 9_007_199_254_740_991L) return null;
            s.Output = CodeText.I(full);
            s.Misread = CodeText.I(early);
            return s;
        }

        /// <summary>
        /// slice: two slices of a word joined tail first, then filtered to vowels or consonants. The misreading
        /// treats the end of the first slice as inclusive.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="word">Lowercase word.</param>
        /// <param name="a">Start of the head slice.</param>
        /// <param name="b">End of the head slice (exclusive).</param>
        /// <param name="c">Start of the tail slice.</param>
        /// <param name="vowels">True keeps vowels, false keeps the other letters.</param>
        /// <returns>Program.</returns>
        public static CodeSnippet Slice(CodeLanguageEnum lang, string word, int a, int b, int c, bool vowels)
        {
            ArgumentNullException.ThrowIfNull(word);
            Guard.Defined(lang, nameof(lang));
            Guard.Range(b, 0, word.Length, nameof(b));
            Guard.Range(a, 0, b, nameof(a));
            Guard.Range(c, 0, word.Length, nameof(c));
            CodeSnippet s = New("slice", lang);
            if (lang == CodeLanguageEnum.Python)
            {
                s.Lines.Add("word = \"" + word + "\"");
                s.Lines.Add("head = word[" + a + ":" + b + "]");
                s.Lines.Add("tail = word[" + c + ":]");
                s.Lines.Add("result = \"\"");
                s.Lines.Add("for ch in tail + head:");
                s.Lines.Add(vowels ? "    if ch in \"aeiou\":" : "    if ch not in \"aeiou\":");
                s.Lines.Add("        result += ch");
                s.Lines.Add("print(result)");
            }
            else
            {
                s.Lines.Add("const word = \"" + word + "\";");
                s.Lines.Add("const head = word.slice(" + a + ", " + b + ");");
                s.Lines.Add("const tail = word.slice(" + c + ");");
                s.Lines.Add("let result = \"\";");
                s.Lines.Add("for (const ch of tail + head) {");
                s.Lines.Add(vowels ? "  if (\"aeiou\".includes(ch)) {" : "  if (!\"aeiou\".includes(ch)) {");
                s.Lines.Add("    result += ch;");
                s.Lines.Add("  }");
                s.Lines.Add("}");
                s.Lines.Add("console.log(result);");
            }
            s.Output = SliceValue(word, a, b, c, vowels);
            s.Misread = SliceValue(word, a, Math.Min(b + 1, word.Length), c, vowels);
            return s;
        }

        /// <summary>
        /// counts: count the letters of a string in a dictionary, find the first most frequent letter, and print it
        /// followed by count * k + the number of distinct letters. The misreading counts the top letter once more.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="text">Lowercase letters. Not empty.</param>
        /// <param name="k">Multiplier. Any value is valid.</param>
        /// <returns>Program.</returns>
        public static CodeSnippet Counts(CodeLanguageEnum lang, string text, int k)
        {
            ArgumentNullException.ThrowIfNull(text);
            Guard.Defined(lang, nameof(lang));
            if (text.Length < 1) throw new ArgumentException("Letters are needed.", nameof(text));
            CodeSnippet s = New("counts", lang);
            if (lang == CodeLanguageEnum.Python)
            {
                s.Lines.Add("counts = {}");
                s.Lines.Add("for ch in \"" + text + "\":");
                s.Lines.Add("    counts[ch] = counts.get(ch, 0) + 1");
                s.Lines.Add("best = \"\"");
                s.Lines.Add("for key in counts:");
                s.Lines.Add("    if counts[key] > counts.get(best, 0):");
                s.Lines.Add("        best = key");
                s.Lines.Add("print(best + str(counts[best] * " + k + " + len(counts)))");
            }
            else
            {
                s.Lines.Add("const counts = {};");
                s.Lines.Add("for (const ch of \"" + text + "\") {");
                s.Lines.Add("  counts[ch] = (counts[ch] || 0) + 1;");
                s.Lines.Add("}");
                s.Lines.Add("let best = \"\";");
                s.Lines.Add("for (const key in counts) {");
                s.Lines.Add("  if (counts[key] > (counts[best] || 0)) {");
                s.Lines.Add("    best = key;");
                s.Lines.Add("  }");
                s.Lines.Add("}");
                s.Lines.Add("console.log(best + String(counts[best] * " + k + " + Object.keys(counts).length));");
            }
            List<char> order = new List<char>();
            Dictionary<char, int> counts = new Dictionary<char, int>();
            foreach (char ch in text)
            {
                if (!counts.ContainsKey(ch))
                {
                    counts[ch] = 0;
                    order.Add(ch);
                }
                counts[ch]++;
            }
            char best = order[0];
            foreach (char ch in order) if (counts[ch] > counts[best]) best = ch;
            s.Output = best + CodeText.I((long)counts[best] * k + order.Count);
            s.Misread = best + CodeText.I((long)(counts[best] + 1) * k + order.Count);
            return s;
        }

        /// <summary>
        /// calls: two small functions, one affine and one that halves even numbers and adds c to odd ones, combined
        /// in nested calls. The misreading treats the second function as always halving.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="f">Name of the affine function.</param>
        /// <param name="g">Name of the halving function.</param>
        /// <param name="a">Multiplier of f. Any value is valid.</param>
        /// <param name="b">Offset of f. Any value is valid.</param>
        /// <param name="c">Offset g adds to odd numbers. Any value is valid.</param>
        /// <param name="n">Argument. Below the largest int.</param>
        /// <param name="form">0: f(g(n)) - g(f(n)); 1: g(g(n)) + f(n); 2: f(g(n) + g(n + 1)).</param>
        /// <returns>Program.</returns>
        public static CodeSnippet Calls(CodeLanguageEnum lang, string f, string g, int a, int b, int c, int n, int form)
        {
            ArgumentNullException.ThrowIfNull(f);
            ArgumentNullException.ThrowIfNull(g);
            Guard.Defined(lang, nameof(lang));
            Guard.Range(n, Int32.MinValue, Int32.MaxValue - 1, nameof(n));
            Guard.Range(form, 0, 2, nameof(form));
            CodeSnippet s = New("calls", lang);
            string expr = form == 0 ? f + "(" + g + "(" + n + ")) - " + g + "(" + f + "(" + n + "))"
                : form == 1 ? g + "(" + g + "(" + n + ")) + " + f + "(" + n + ")"
                : f + "(" + g + "(" + n + ") + " + g + "(" + (n + 1) + "))";
            if (lang == CodeLanguageEnum.Python)
            {
                s.Lines.Add("def " + f + "(x):");
                s.Lines.Add("    return x * " + a + " + " + b);
                s.Lines.Add("");
                s.Lines.Add("def " + g + "(x):");
                s.Lines.Add("    if x % 2 == 0:");
                s.Lines.Add("        return x // 2");
                s.Lines.Add("    return x + " + c);
                s.Lines.Add("");
                s.Lines.Add("print(" + expr + ")");
            }
            else
            {
                s.Lines.Add("function " + f + "(x) {");
                s.Lines.Add("  return x * " + a + " + " + b + ";");
                s.Lines.Add("}");
                s.Lines.Add("function " + g + "(x) {");
                s.Lines.Add("  if (x % 2 === 0) {");
                s.Lines.Add("    return Math.floor(x / 2);");
                s.Lines.Add("  }");
                s.Lines.Add("  return x + " + c + ";");
                s.Lines.Add("}");
                s.Lines.Add("console.log(" + expr + ");");
            }
            s.Output = CodeText.I(CallsValue(a, b, c, n, form, false));
            s.Misread = CodeText.I(CallsValue(a, b, c, n, form, true));
            return s;
        }

        /// <summary>
        /// pairs: count pairs i &lt; j below n whose sum (or product) leaves remainder r modulo m. The misreading
        /// also counts i == j.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="v">Counter name.</param>
        /// <param name="n">Bound. 0 to 10,000.</param>
        /// <param name="m">Modulus. At least 1.</param>
        /// <param name="r">Remainder. Any value is valid.</param>
        /// <param name="sum">True for i + j, false for i * j.</param>
        /// <returns>Program.</returns>
        public static CodeSnippet Pairs(CodeLanguageEnum lang, string v, int n, int m, int r, bool sum)
        {
            ArgumentNullException.ThrowIfNull(v);
            Guard.Defined(lang, nameof(lang));
            Guard.Range(n, 0, _MaxLoop, nameof(n));
            ArgumentOutOfRangeException.ThrowIfLessThan(m, 1);
            CodeSnippet s = New("pairs", lang);
            string op = sum ? "+" : "*";
            if (lang == CodeLanguageEnum.Python)
            {
                s.Lines.Add(v + " = 0");
                s.Lines.Add("for i in range(" + n + "):");
                s.Lines.Add("    for j in range(i + 1, " + n + "):");
                s.Lines.Add("        if (i " + op + " j) % " + m + " == " + r + ":");
                s.Lines.Add("            " + v + " += 1");
                s.Lines.Add("print(" + v + ")");
            }
            else
            {
                s.Lines.Add("let " + v + " = 0;");
                s.Lines.Add("for (let i = 0; i < " + n + "; i++) {");
                s.Lines.Add("  for (let j = i + 1; j < " + n + "; j++) {");
                s.Lines.Add("    if ((i " + op + " j) % " + m + " === " + r + ") {");
                s.Lines.Add("      " + v + " += 1;");
                s.Lines.Add("    }");
                s.Lines.Add("  }");
                s.Lines.Add("}");
                s.Lines.Add("console.log(" + v + ");");
            }
            long count = 0;
            long loose = 0;
            for (int i = 0; i < n; i++)
            {
                for (int j = i; j < n; j++)
                {
                    long x = sum ? i + j : i * j;
                    if (x % m != r) continue;
                    loose++;
                    if (j > i) count++;
                }
            }
            s.Output = CodeText.I(count);
            s.Misread = CodeText.I(loose);
            return s;
        }

        /// <summary>
        /// rotate: rotate a list left k times by taking from the front and appending, then add the item at p and the
        /// last item. The misreading rotates right.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="v">List name.</param>
        /// <param name="items">Distinct items. At least one.</param>
        /// <param name="k">Rotations. 0 to 10,000.</param>
        /// <param name="p">Index read after rotating. From 0 to below the number of items.</param>
        /// <returns>Program.</returns>
        public static CodeSnippet Rotate(CodeLanguageEnum lang, string v, List<long> items, int k, int p)
        {
            ArgumentNullException.ThrowIfNull(v);
            ArgumentNullException.ThrowIfNull(items);
            Guard.Defined(lang, nameof(lang));
            if (items.Count < 1) throw new ArgumentException("Items are needed.", nameof(items));
            Guard.Range(k, 0, _MaxLoop, nameof(k));
            Guard.Range(p, 0, items.Count - 1, nameof(p));
            CodeSnippet s = New("rotate", lang);
            if (lang == CodeLanguageEnum.Python)
            {
                s.Lines.Add(v + " = " + CodeText.List(items));
                s.Lines.Add("for _ in range(" + k + "):");
                s.Lines.Add("    first = " + v + ".pop(0)");
                s.Lines.Add("    " + v + ".append(first)");
                s.Lines.Add("total = " + v + "[" + p + "] + " + v + "[-1]");
                s.Lines.Add("print(total)");
            }
            else
            {
                s.Lines.Add("const " + v + " = " + CodeText.List(items) + ";");
                s.Lines.Add("for (let t = 0; t < " + k + "; t++) {");
                s.Lines.Add("  const first = " + v + ".shift();");
                s.Lines.Add("  " + v + ".push(first);");
                s.Lines.Add("}");
                s.Lines.Add("const total = " + v + "[" + p + "] + " + v + "[" + v + ".length - 1];");
                s.Lines.Add("console.log(total);");
            }
            int len = items.Count;
            s.Output = CodeText.I(items[(p + k) % len] + items[(len - 1 + k) % len]);
            s.Misread = CodeText.I(items[(((p - k) % len) + len) % len] + items[(((len - 1 - k) % len) + len) % len]);
            return s;
        }

        /// <summary>
        /// filter: keep x // d for items divisible by d or (and) above t, then print the sum plus the count kept.
        /// The misreading swaps or and and.
        /// </summary>
        /// <param name="lang">Language.</param>
        /// <param name="nums">Positive numbers.</param>
        /// <param name="d">Divisor. At least 1.</param>
        /// <param name="t">Threshold. Any value is valid.</param>
        /// <param name="useOr">True for or, false for and.</param>
        /// <returns>Program.</returns>
        public static CodeSnippet Filter(CodeLanguageEnum lang, List<long> nums, int d, int t, bool useOr)
        {
            ArgumentNullException.ThrowIfNull(nums);
            Guard.Defined(lang, nameof(lang));
            ArgumentOutOfRangeException.ThrowIfLessThan(d, 1);
            CodeSnippet s = New("filter", lang);
            if (lang == CodeLanguageEnum.Python)
            {
                s.Lines.Add("nums = " + CodeText.List(nums));
                s.Lines.Add("kept = []");
                s.Lines.Add("for x in nums:");
                s.Lines.Add("    if x % " + d + " == 0 " + (useOr ? "or" : "and") + " x > " + t + ":");
                s.Lines.Add("        kept.append(x // " + d + ")");
                s.Lines.Add("total = 0");
                s.Lines.Add("for v in kept:");
                s.Lines.Add("    total += v");
                s.Lines.Add("print(total + len(kept))");
            }
            else
            {
                s.Lines.Add("const nums = " + CodeText.List(nums) + ";");
                s.Lines.Add("const kept = [];");
                s.Lines.Add("for (const x of nums) {");
                s.Lines.Add("  if (x % " + d + " === 0 " + (useOr ? "||" : "&&") + " x > " + t + ") {");
                s.Lines.Add("    kept.push(Math.floor(x / " + d + "));");
                s.Lines.Add("  }");
                s.Lines.Add("}");
                s.Lines.Add("let total = 0;");
                s.Lines.Add("for (const v of kept) {");
                s.Lines.Add("  total += v;");
                s.Lines.Add("}");
                s.Lines.Add("console.log(total + kept.length);");
            }
            s.Output = CodeText.I(FilterValue(nums, d, t, useOr));
            s.Misread = CodeText.I(FilterValue(nums, d, t, !useOr));
            return s;
        }

        private static CodeSnippet New(string shape, CodeLanguageEnum lang)
        {
            return new CodeSnippet { Shape = shape, Language = lang };
        }

        private static long LoopModValue(int start, int a, int b, int m, int r, int k, int mul)
        {
            long v = start;
            for (int i = a; i < b; i++) v += i % m == r ? (long)i * mul : k;
            return v;
        }

        private static long DigitsFold(List<long> digits, int mode)
        {
            long acc = 0;
            foreach (long d in digits)
            {
                if (mode == 0) acc += d;
                else if (mode == 1) acc = d > acc ? d : acc;
                else acc = acc * 10 + d;
            }
            return acc;
        }

        private static string SliceValue(string word, int a, int b, int c, bool vowels)
        {
            string head = word.Substring(a, b - a);
            string tail = word.Substring(c);
            StringBuilder sb = new StringBuilder();
            foreach (char ch in tail + head)
                if ("aeiou".IndexOf(ch, StringComparison.Ordinal) >= 0 == vowels) sb.Append(ch);
            return sb.ToString();
        }

        private static long CallsValue(int a, int b, int c, long n, int form, bool alwaysHalve)
        {
            Func<long, long> f = x => x * a + b;
            Func<long, long> g = x => x % 2 == 0 || alwaysHalve ? CodeText.FloorDiv(x, 2) : x + c;
            if (form == 0) return f(g(n)) - g(f(n));
            if (form == 1) return g(g(n)) + f(n);
            return f(g(n) + g(n + 1));
        }

        private static long FilterValue(List<long> nums, int d, int t, bool useOr)
        {
            long total = 0;
            long kept = 0;
            foreach (long x in nums)
            {
                bool div = x % d == 0;
                bool big = x > t;
                if (useOr ? div || big : div && big)
                {
                    total += CodeText.FloorDiv(x, d);
                    kept++;
                }
            }
            return total + kept;
        }
    }
}

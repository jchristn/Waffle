namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The integer mean of the best run of size consecutive values.
    /// </summary>
    public class BestWindowShape : ICodeFunctionShape
    {
        private static readonly List<string> _Names = new List<string> { "best_window", "max_window_mean", "top_block_average", "peak_window", "best_run_mean" };

        private static readonly List<CodeMutation> _Mutations = new List<CodeMutation>
        {
            new CodeMutation("init", CodeBugCategories.WrongInitialValue),
            new CodeMutation("obo", CodeBugCategories.OffByOne),
            new CodeMutation("op", CodeBugCategories.WrongOperator),
            new CodeMutation("var", CodeBugCategories.WrongVariable),
            new CodeMutation("ret", CodeBugCategories.MissingReturn),
            new CodeMutation("div", CodeBugCategories.IntegerDivision)
        };

        /// <inheritdoc />
        public string Id
        {
            get { return "bestWindow"; }
        }

        /// <inheritdoc />
        public IReadOnlyList<string> Names
        {
            get { return _Names; }
        }

        /// <inheritdoc />
        public IReadOnlyList<CodeMutation> Mutations
        {
            get { return _Mutations; }
        }

        /// <inheritdoc />
        public CodeInput RandomInput(SeededRandom random)
        {
            ArgumentNullException.ThrowIfNull(random);
            CodeInput input = new CodeInput { Argument = random.Range(2, 4) };
            int len = random.Range(6, 9);
            for (int i = 0; i < len; i++) input.Values.Add(random.Range(1, 50));
            return input;
        }

        /// <inheritdoc />
        public CodeFunction Write(CodeLanguageEnum language, string name, string? mutation)
        {
            ArgumentNullException.ThrowIfNull(name);
            Guard.Defined(language, nameof(language));
            CodeFunction f = new CodeFunction { Name = name, Language = language };
            if (language == CodeLanguageEnum.Python)
            {
                f.Add("def " + name + "(values, size):");
                f.Add("    if size <= 0 or size > len(values):");
                f.Add("        return 0");
                f.Add("    best = 0");
                f.Site(mutation == "obo" ? "    for start in range(len(values) - size):" : "    for start in range(len(values) - size + 1):", "obo");
                f.Site(mutation == "init" ? "        window = 1" : "        window = 0", "init");
                f.Add("        for k in range(start, start + size):");
                f.Site(mutation == "var" ? "            window += values[start]" : "            window += values[k]", "var");
                f.Site(mutation == "op" ? "        if window < best:" : "        if window > best:", "op");
                f.Add("            best = window");
                f.Site(mutation == "ret" ? "    best // size" : mutation == "div" ? "    return best / size" : "    return best // size", "ret", "div");
            }
            else
            {
                f.Add("function " + name + "(values, size) {");
                f.Add("  if (size <= 0 || size > values.length) {");
                f.Add("    return 0;");
                f.Add("  }");
                f.Add("  let best = 0;");
                f.Site(mutation == "obo" ? "  for (let start = 0; start < values.length - size; start++) {" : "  for (let start = 0; start <= values.length - size; start++) {", "obo");
                f.Site(mutation == "init" ? "    let window = 1;" : "    let window = 0;", "init");
                f.Add("    for (let k = start; k < start + size; k++) {");
                f.Site(mutation == "var" ? "      window += values[start];" : "      window += values[k];", "var");
                f.Add("    }");
                f.Site(mutation == "op" ? "    if (window < best) {" : "    if (window > best) {", "op");
                f.Add("      best = window;");
                f.Add("    }");
                f.Add("  }");
                f.Site(mutation == "ret" ? "  Math.floor(best / size);" : mutation == "div" ? "  return best / size;" : "  return Math.floor(best / size);", "ret", "div");
                f.Add("}");
            }
            return f;
        }

        /// <inheritdoc />
        public CodeValue Run(CodeInput input, string? mutation)
        {
            ArgumentNullException.ThrowIfNull(input);
            List<long> v = input.Values;
            long size = input.Argument ?? 0;
            if (size <= 0 || size > v.Count) return CodeValue.Int(0);
            long best = 0;
            long starts = mutation == "obo" ? v.Count - size : v.Count - size + 1;
            for (int start = 0; start < starts; start++)
            {
                long window = mutation == "init" ? 1 : 0;
                for (int k = start; k < start + size; k++) window += mutation == "var" ? v[start] : v[k];
                if (mutation == "op" ? window < best : window > best) best = window;
            }
            if (mutation == "ret") return CodeValue.None();
            if (mutation == "div") return CodeValue.Float(best / (double)size);
            return CodeValue.Int(CodeText.FloorDiv(best, size));
        }
    }
}

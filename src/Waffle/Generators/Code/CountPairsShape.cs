namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The number of index pairs i &lt; j whose values add up to a target.
    /// </summary>
    public class CountPairsShape : ICodeFunctionShape
    {
        private static readonly List<string> _Names = new List<string> { "count_pairs", "pairs_with_sum", "matching_pairs", "sum_pairs", "pair_count" };

        private static readonly List<CodeMutation> _Mutations = new List<CodeMutation>
        {
            new CodeMutation("init", CodeBugCategories.WrongInitialValue),
            new CodeMutation("obo", CodeBugCategories.OffByOne),
            new CodeMutation("op", CodeBugCategories.WrongOperator),
            new CodeMutation("var", CodeBugCategories.WrongVariable),
            new CodeMutation("ret", CodeBugCategories.MissingReturn)
        };

        /// <inheritdoc />
        public string Id
        {
            get { return "countPairs"; }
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
            CodeInput input = new CodeInput();
            int len = random.Range(5, 8);
            for (int i = 0; i < len; i++) input.Values.Add(random.Range(1, 20));
            input.Argument = input.Values[random.Next(len)] + input.Values[random.Next(len)];
            return input;
        }

        /// <inheritdoc />
        public CodeFunction Write(CodeLanguageEnum language, string name, string? mutation)
        {
            ArgumentNullException.ThrowIfNull(name);
            Guard.Defined(language, nameof(language));
            CodeFunction f = new CodeFunction { Name = name, Language = language };
            string left = mutation == "var" ? "values[i] + values[i]" : "values[i] + values[j]";
            if (language == CodeLanguageEnum.Python)
            {
                f.Add("def " + name + "(values, target):");
                f.Add("    if len(values) < 2:");
                f.Add("        return 0");
                f.Site(mutation == "init" ? "    pairs = 1" : "    pairs = 0", "init");
                f.Add("    n = len(values)");
                f.Add("    for i in range(n):");
                f.Site(mutation == "obo" ? "        for j in range(i, n):" : "        for j in range(i + 1, n):", "obo");
                f.Site("            if " + left + (mutation == "op" ? " <= " : " == ") + "target:", "op", "var");
                f.Add("                pairs += 1");
                f.Site(mutation == "ret" ? "    pairs" : "    return pairs", "ret");
            }
            else
            {
                f.Add("function " + name + "(values, target) {");
                f.Add("  if (values.length < 2) {");
                f.Add("    return 0;");
                f.Add("  }");
                f.Site(mutation == "init" ? "  let pairs = 1;" : "  let pairs = 0;", "init");
                f.Add("  const n = values.length;");
                f.Add("  for (let i = 0; i < n; i++) {");
                f.Site(mutation == "obo" ? "    for (let j = i; j < n; j++) {" : "    for (let j = i + 1; j < n; j++) {", "obo");
                f.Site("      if (" + left + (mutation == "op" ? " <= " : " === ") + "target) {", "op", "var");
                f.Add("        pairs += 1;");
                f.Add("      }");
                f.Add("    }");
                f.Add("  }");
                f.Site(mutation == "ret" ? "  pairs;" : "  return pairs;", "ret");
                f.Add("}");
            }
            return f;
        }

        /// <inheritdoc />
        public CodeValue Run(CodeInput input, string? mutation)
        {
            ArgumentNullException.ThrowIfNull(input);
            List<long> v = input.Values;
            long target = input.Argument ?? 0;
            if (v.Count < 2) return CodeValue.Int(0);
            long pairs = mutation == "init" ? 1 : 0;
            for (int i = 0; i < v.Count; i++)
            {
                for (int j = mutation == "obo" ? i : i + 1; j < v.Count; j++)
                {
                    long left = mutation == "var" ? v[i] + v[i] : v[i] + v[j];
                    if (mutation == "op" ? left <= target : left == target) pairs++;
                }
            }
            return mutation == "ret" ? CodeValue.None() : CodeValue.Int(pairs);
        }
    }
}

namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The sum of the values with each value capped at a limit.
    /// </summary>
    public class CappedSumShape : ICodeFunctionShape
    {
        private static readonly List<string> _Names = new List<string> { "capped_sum", "sum_with_cap", "clipped_total", "bounded_sum", "limited_total" };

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
            get { return "cappedSum"; }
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
            CodeInput input = new CodeInput { Argument = random.Range(10, 40) };
            int len = random.Range(5, 8);
            for (int i = 0; i < len; i++) input.Values.Add(random.Range(1, 60));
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
                f.Add("def " + name + "(values, cap):");
                f.Add("    if len(values) == 0:");
                f.Add("        return 0");
                f.Site(mutation == "init" ? "    total = 1" : "    total = 0", "init");
                f.Site(mutation == "obo" ? "    for i in range(1, len(values)):" : "    for i in range(len(values)):", "obo");
                f.Add("        v = values[i]");
                f.Site(mutation == "op" ? "        if v < cap:" : "        if v > cap:", "op");
                f.Site(mutation == "var" ? "            total += v" : "            total += cap", "var");
                f.Add("        else:");
                f.Add("            total += v");
                f.Site(mutation == "ret" ? "    total" : "    return total", "ret");
            }
            else
            {
                f.Add("function " + name + "(values, cap) {");
                f.Add("  if (values.length === 0) {");
                f.Add("    return 0;");
                f.Add("  }");
                f.Site(mutation == "init" ? "  let total = 1;" : "  let total = 0;", "init");
                f.Site(mutation == "obo" ? "  for (let i = 1; i < values.length; i++) {" : "  for (let i = 0; i < values.length; i++) {", "obo");
                f.Add("    const v = values[i];");
                f.Site(mutation == "op" ? "    if (v < cap) {" : "    if (v > cap) {", "op");
                f.Site(mutation == "var" ? "      total += v;" : "      total += cap;", "var");
                f.Add("    } else {");
                f.Add("      total += v;");
                f.Add("    }");
                f.Add("  }");
                f.Site(mutation == "ret" ? "  total;" : "  return total;", "ret");
                f.Add("}");
            }
            return f;
        }

        /// <inheritdoc />
        public CodeValue Run(CodeInput input, string? mutation)
        {
            ArgumentNullException.ThrowIfNull(input);
            List<long> v = input.Values;
            long cap = input.Argument ?? 0;
            if (v.Count == 0) return CodeValue.Int(0);
            long total = mutation == "init" ? 1 : 0;
            for (int i = mutation == "obo" ? 1 : 0; i < v.Count; i++)
            {
                long x = v[i];
                if (mutation == "op" ? x < cap : x > cap) total += mutation == "var" ? x : cap;
                else total += x;
            }
            return mutation == "ret" ? CodeValue.None() : CodeValue.Int(total);
        }
    }
}

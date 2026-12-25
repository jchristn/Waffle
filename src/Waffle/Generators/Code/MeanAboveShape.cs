namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The integer mean of the values above a limit (0 when none is).
    /// </summary>
    public class MeanAboveShape : ICodeFunctionShape
    {
        private static readonly List<string> _Names = new List<string> { "mean_above", "average_over", "high_mean", "mean_of_large", "avg_above_limit" };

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
            get { return "meanAbove"; }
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
            CodeInput input = new CodeInput { Argument = random.Range(5, 40) };
            int len = random.Range(5, 8);
            for (int i = 0; i < len; i++) input.Values.Add(random.Range(1, 60));
            if (random.Next(2) == 0) input.Values[random.Next(len)] = input.Argument.Value;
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
                f.Add("def " + name + "(values, limit):");
                f.Site(mutation == "init" ? "    total = 1" : "    total = 0", "init");
                f.Add("    count = 0");
                f.Site(mutation == "obo" ? "    for i in range(len(values) - 1):" : "    for i in range(len(values)):", "obo");
                f.Add("        v = values[i]");
                f.Site(mutation == "op" ? "        if v >= limit:" : "        if v > limit:", "op");
                f.Site(mutation == "var" ? "            total += i" : "            total += v", "var");
                f.Add("            count += 1");
                f.Add("    if count == 0:");
                f.Add("        return 0");
                f.Site(mutation == "ret" ? "    total // count" : mutation == "div" ? "    return total / count" : "    return total // count", "ret", "div");
            }
            else
            {
                f.Add("function " + name + "(values, limit) {");
                f.Site(mutation == "init" ? "  let total = 1;" : "  let total = 0;", "init");
                f.Add("  let count = 0;");
                f.Site(mutation == "obo" ? "  for (let i = 0; i < values.length - 1; i++) {" : "  for (let i = 0; i < values.length; i++) {", "obo");
                f.Add("    const v = values[i];");
                f.Site(mutation == "op" ? "    if (v >= limit) {" : "    if (v > limit) {", "op");
                f.Site(mutation == "var" ? "      total += i;" : "      total += v;", "var");
                f.Add("      count += 1;");
                f.Add("    }");
                f.Add("  }");
                f.Add("  if (count === 0) {");
                f.Add("    return 0;");
                f.Add("  }");
                f.Site(mutation == "ret" ? "  Math.floor(total / count);" : mutation == "div" ? "  return total / count;" : "  return Math.floor(total / count);", "ret", "div");
                f.Add("}");
            }
            return f;
        }

        /// <inheritdoc />
        public CodeValue Run(CodeInput input, string? mutation)
        {
            ArgumentNullException.ThrowIfNull(input);
            long limit = input.Argument ?? 0;
            long total = mutation == "init" ? 1 : 0;
            long count = 0;
            int end = mutation == "obo" ? input.Values.Count - 1 : input.Values.Count;
            for (int i = 0; i < end; i++)
            {
                long v = input.Values[i];
                if (mutation == "op" ? v >= limit : v > limit)
                {
                    total += mutation == "var" ? i : v;
                    count++;
                }
            }
            if (count == 0) return CodeValue.Int(0);
            if (mutation == "ret") return CodeValue.None();
            if (mutation == "div") return CodeValue.Float(total / (double)count);
            return CodeValue.Int(CodeText.FloorDiv(total, count));
        }
    }
}

namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Hashing;

    /// <summary>
    /// The largest rise from an earlier low to a later price.
    /// </summary>
    public class MaxGainShape : ICodeFunctionShape
    {
        private static readonly List<string> _Names = new List<string> { "max_gain", "best_profit", "largest_rise", "max_increase", "best_gain" };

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
            get { return "maxGain"; }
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
            int len = random.Range(6, 9);
            for (int i = 0; i < len; i++) input.Values.Add(random.Range(5, 99));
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
                f.Add("def " + name + "(prices):");
                f.Add("    if len(prices) == 0:");
                f.Add("        return 0");
                f.Site(mutation == "init" ? "    lowest = 0" : "    lowest = prices[0]", "init");
                f.Add("    best = 0");
                f.Site(mutation == "obo" ? "    for i in range(1, len(prices) - 1):" : "    for i in range(1, len(prices)):", "obo");
                f.Add("        price = prices[i]");
                f.Site(mutation == "op" ? "        if price > lowest:" : "        if price < lowest:", "op");
                f.Add("            lowest = price");
                f.Site(mutation == "var" ? "        gain = price - best" : "        gain = price - lowest", "var");
                f.Add("        if gain > best:");
                f.Add("            best = gain");
                f.Site(mutation == "ret" ? "    best" : "    return best", "ret");
            }
            else
            {
                f.Add("function " + name + "(prices) {");
                f.Add("  if (prices.length === 0) {");
                f.Add("    return 0;");
                f.Add("  }");
                f.Site(mutation == "init" ? "  let lowest = 0;" : "  let lowest = prices[0];", "init");
                f.Add("  let best = 0;");
                f.Site(mutation == "obo" ? "  for (let i = 1; i < prices.length - 1; i++) {" : "  for (let i = 1; i < prices.length; i++) {", "obo");
                f.Add("    const price = prices[i];");
                f.Site(mutation == "op" ? "    if (price > lowest) {" : "    if (price < lowest) {", "op");
                f.Add("      lowest = price;");
                f.Add("    }");
                f.Site(mutation == "var" ? "    const gain = price - best;" : "    const gain = price - lowest;", "var");
                f.Add("    if (gain > best) {");
                f.Add("      best = gain;");
                f.Add("    }");
                f.Add("  }");
                f.Site(mutation == "ret" ? "  best;" : "  return best;", "ret");
                f.Add("}");
            }
            return f;
        }

        /// <inheritdoc />
        public CodeValue Run(CodeInput input, string? mutation)
        {
            ArgumentNullException.ThrowIfNull(input);
            List<long> p = input.Values;
            if (p.Count == 0) return CodeValue.Int(0);
            long lowest = mutation == "init" ? 0 : p[0];
            long best = 0;
            int end = mutation == "obo" ? p.Count - 1 : p.Count;
            for (int i = 1; i < end; i++)
            {
                long price = p[i];
                if (mutation == "op" ? price > lowest : price < lowest) lowest = price;
                long gain = price - (mutation == "var" ? best : lowest);
                if (gain > best) best = gain;
            }
            return mutation == "ret" ? CodeValue.None() : CodeValue.Int(best);
        }
    }
}

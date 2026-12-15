namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.complexity: a generated function of n (constant loops, halving and doubling loops, fixed-size inner
    /// loops, geometric loops, memoized and plain recursion, nested loops); the answers are its time complexity
    /// (complexityClass checker) and how many times its marked line runs for one call (exactAnswer, tag COUNT).
    /// Known-flaw hint: the class a surface reading gives and a count off by one.
    /// </summary>
    public class CodeComplexityGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "codeComplexity"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            CodeLanguageEnum lang = CodeText.PickLanguage(context.Random);
            ComplexityProgram p = CodeComplexityPrograms.Random(context.Random, lang);
            string marker = lang == CodeLanguageEnum.Python ? "# here" : "// here";
            string prompt = "Here is a " + CodeText.LanguageName(lang) + " function.\n\n" + CodeText.Fence(lang, p.Text()) +
                "\n\nWhat is its time complexity in n" + (p.Shape == "memo" ? ", for a call with an empty memo" : "") + "? Choose one of " +
                String.Join(", ", ComplexityClassChecker.Classes.Select(ComplexityClassChecker.Display)) + ".\n" +
                "Also, how many times does the line marked `" + marker + "` run during the call `" + p.Call + "` (count every execution, including those in recursive calls)?\n" +
                "End with two lines: ANSWER: <complexity> and COUNT: <number>.";
            string cls = ComplexityClassChecker.Display(p.Class);
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "The marked line runs " + p.Count + " times for that call, and the work grows as " + cls + ".\nANSWER: " + cls + "\nCOUNT: " + p.Count);
            c.Parameters["language"] = CodeText.FenceTag(lang);
            c.Parameters["shape"] = p.Shape;
            c.Parameters["class"] = p.Class;
            CaseKit.Grader(c, "checker", CaseKit.Checker("class", ComplexityClassChecker.CheckerName, new Dictionary<string, string>(StringComparer.Ordinal) { { "expected", p.Class } }));
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("count", "COUNT", CaseKit.I(p.Count)));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "It looks like " + ComplexityClassChecker.Display(p.Naive) + ".\nANSWER: " + ComplexityClassChecker.Display(p.Naive) + "\nCOUNT: " + (p.Count + 1));
            return new List<CaseInstance> { c };
        }
    }
}

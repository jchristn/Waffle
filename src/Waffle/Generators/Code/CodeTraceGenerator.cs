namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.trace: a short Python or JavaScript program built from seeded pieces (loops, conditionals, list and
    /// dictionary operations, string slicing, integer division and modulo, nested calls); the answer is exactly what
    /// it prints, computed by the generator. Known-flaw hint: the output of a plausible misreading.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class CodeTraceGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "codeTrace"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            CodeLanguageEnum lang = CodeText.PickLanguage(context.Random);
            int level = LevelKit.PickOrNone(context, 5);
            CodeSnippet s = level < 2 ? CodeTracePrograms.Random(context.Random, lang) : CodeTraceRuns.Build(context.Random, lang, level, LevelKit.Turn(context, CodeTraceRuns.Shapes.Count));
            string prompt = "What does this " + CodeText.LanguageName(lang) + " program print?\n\n" + CodeText.Fence(lang, s.Text()) +
                "\n\nWork it out by reading the code. End with a final line in the form ANSWER: <value>, where the value is exactly what the program prints.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "The program prints " + s.Output + ".\nANSWER: " + s.Output);
            c.Parameters["language"] = CodeText.FenceTag(lang);
            c.Parameters["shape"] = s.Shape;
            if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("output", null, s.Output));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "The program prints " + s.Misread + ".\nANSWER: " + s.Misread);
            return new List<CaseInstance> { c };
        }
    }
}

namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using Waffle.Cases;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.trace: a short Python or JavaScript program built from seeded pieces (loops, conditionals, list and
    /// dictionary operations, string slicing, integer division and modulo, nested calls); the answer is exactly what
    /// it prints, computed by the generator. Known-flaw hint: the output of a plausible misreading.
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
            CodeSnippet s = CodeTracePrograms.Random(context.Random, lang);
            string prompt = "What does this " + CodeText.LanguageName(lang) + " program print?\n\n" + CodeText.Fence(lang, s.Text()) +
                "\n\nWork it out by reading the code. End with a final line in the form ANSWER: <value>, where the value is exactly what the program prints.";
            CaseInstance c = CaseKit.Single(context, null, null, prompt, "The program prints " + s.Output + ".\nANSWER: " + s.Output);
            c.Parameters["language"] = CodeText.FenceTag(lang);
            c.Parameters["shape"] = s.Shape;
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("output", null, s.Output));
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "The program prints " + s.Misread + ".\nANSWER: " + s.Misread);
            return new List<CaseInstance> { c };
        }
    }
}

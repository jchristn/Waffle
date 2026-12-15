namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.edit: a numbered function, a described one-line edit and a call; the answers are what the call returns
    /// before and after the edit. Known-flaw hint: the value before the edit given as the answer after it.
    /// </summary>
    public class CodeEditGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "codeEdit"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            for (int attempt = 0; attempt < 500; attempt++)
            {
                ICodeFunctionShape shape = context.Random.Pick(CodeFunctionShapes.All);
                CodeLanguageEnum lang = CodeText.PickLanguage(context.Random);
                string name = CodeText.Identifier(lang, context.Random.Pick(shape.Names));
                CodeMutation mutation = context.Random.Pick(shape.Mutations.Where(m => m.Category != CodeBugCategories.MissingReturn).ToList());
                CodeInput input = shape.RandomInput(context.Random);
                CodeValue before = shape.Run(input, null);
                CodeValue after = shape.Run(input, mutation.Key);
                if (before.Integer == null || after.IsNone || after.SameAs(before)) continue;
                if (after.Real != null && !after.IsFractional) continue;
                CodeFunction good = shape.Write(lang, name, null);
                CodeFunction edited = shape.Write(lang, name, mutation.Key);
                int line = edited.Sites[mutation.Key];
                string call = input.Call(name);
                string prompt = "Here is a " + CodeText.LanguageName(lang) + " function.\n\n" + CodeText.Fence(lang, good.Numbered()) +
                    "\n\nSomeone changes line " + line + " from `" + good.Lines[line - 1].Trim() + "` to `" + edited.Lines[line - 1].Trim() + "` (the indentation stays the same) and changes nothing else.\n\n" +
                    "What does `" + call + "` return before the change, and what does it return after it? End with two lines: BEFORE: <value before the change> and ANSWER: <value after the change>.";
                string b = before.Render(lang);
                string a = after.Render(lang);
                CaseInstance c = CaseKit.Single(context, null, null, prompt, "Before the change the call returns " + b + "; after it, " + a + ".\nBEFORE: " + b + "\nANSWER: " + a);
                c.Parameters["language"] = CodeText.FenceTag(lang);
                c.Parameters["shape"] = shape.Id;
                c.Parameters["mutation"] = mutation.Key;
                CaseKit.Grader(c, "exactAnswer",
                    CaseKit.Exact("before", "BEFORE", b),
                    CaseKit.Exact("after", null, a));
                CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "The change does not matter for this input.\nBEFORE: " + b + "\nANSWER: " + b);
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("code.edit: no suitable edit found.");
        }
    }
}

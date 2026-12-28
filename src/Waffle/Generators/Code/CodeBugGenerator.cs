namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.bug and code.bug.none: a numbered function and a failing test with its input, expected value and actual
    /// value. With option planted (default true) one line carries a planted bug and the actual value is what the
    /// buggy function really returns; the answer is the line number and the bug category. With planted false the
    /// function is correct and the test expects a wrong value; the answer is NONE and the value the function really
    /// returns. Known-flaw hint: blame another plausible line.
    /// Option levels has the levels that the variants go through, 1 to 5. Level 1 and cases without the option are as described here.
    /// </summary>
    public class CodeBugGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "codeBug"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool planted = context.GetBool("planted", true);
            int level = LevelKit.PickOrNone(context, 5);
            if (level > 1) return new List<CaseInstance> { CodeBugProgram.Build(context, planted, level) };
            for (int attempt = 0; attempt < 500; attempt++)
            {
                ICodeFunctionShape shape = context.Random.Pick(CodeFunctionShapes.All);
                CodeLanguageEnum lang = CodeText.PickLanguage(context.Random);
                string name = CodeText.Identifier(lang, context.Random.Pick(shape.Names));
                CodeMutation mutation = context.Random.Pick(shape.Mutations);
                CodeInput input = shape.RandomInput(context.Random);
                CodeValue correct = shape.Run(input, null);
                if (correct.Integer == null) continue;
                CaseInstance? c = planted
                    ? Planted(context, shape, lang, name, mutation, input, correct)
                    : Control(context, shape, lang, name, input, correct);
                if (c == null) continue;
                c.Parameters["language"] = CodeText.FenceTag(lang);
                c.Parameters["shape"] = shape.Id;
                if (level > 0) c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("code.bug: no suitable function found.");
        }

        /// <summary>
        /// The prompt shared by both variants, so a model cannot tell them apart from the wording.
        /// </summary>
        /// <param name="f">Function as shown.</param>
        /// <param name="call">Test call.</param>
        /// <param name="expected">Expected value as the test states it.</param>
        /// <param name="actual">Actual value.</param>
        /// <returns>Prompt.</returns>
        public static string Prompt(CodeFunction f, string call, string expected, string actual)
        {
            ArgumentNullException.ThrowIfNull(f);
            ArgumentNullException.ThrowIfNull(call);
            ArgumentNullException.ThrowIfNull(expected);
            ArgumentNullException.ThrowIfNull(actual);
            return Prompt(f, "", call, expected, actual);
        }

        /// <summary>
        /// Build the question, with a sentence that says what the function is for.
        /// </summary>
        /// <param name="f">The function.</param>
        /// <param name="purpose">What the function should do, or an empty string.</param>
        /// <param name="call">The call of the test.</param>
        /// <param name="expected">What the test expects.</param>
        /// <param name="actual">What the function returns.</param>
        /// <returns>The prompt.</returns>
        /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
        public static string Prompt(CodeFunction f, string purpose, string call, string expected, string actual)
        {
            ArgumentNullException.ThrowIfNull(f);
            ArgumentNullException.ThrowIfNull(purpose);
            ArgumentNullException.ThrowIfNull(call);
            ArgumentNullException.ThrowIfNull(expected);
            ArgumentNullException.ThrowIfNull(actual);
            return "A test of this " + CodeText.LanguageName(f.Language) + " function fails." + (purpose.Length > 0 ? " " + purpose : "") + "\n\n" + CodeText.Fence(f.Language, f.Numbered()) +
                "\n\nTest: `" + call + "` should return " + expected + ", but it returns " + actual + ".\n\n" +
                "Either exactly one line of the function has a bug, or the function is correct and the test expects the wrong value. Decide which.\n" +
                "- If a line has the bug, end with two lines: ANSWER: <line number> and CATEGORY: <one of " + String.Join(", ", CodeBugCategories.All) + ">.\n" +
                "- If the function is correct, end with two lines: ANSWER: NONE and EXPECTED: <the value the function really returns for this input>.\n\nThe categories:\n" + CodeBugCategories.Explained();
        }

        private static CaseInstance? Planted(GeneratorContext context, ICodeFunctionShape shape, CodeLanguageEnum lang, string name, CodeMutation mutation, CodeInput input, CodeValue correct)
        {
            CodeValue actual = shape.Run(input, mutation.Key);
            if (actual.SameAs(correct)) return null;
            if (actual.Real != null && !actual.IsFractional) return null;
            CodeFunction good = shape.Write(lang, name, null);
            CodeFunction bad = shape.Write(lang, name, mutation.Key);
            int line = bad.Sites[mutation.Key];
            string[] accepted = CodeBugCategories.AcceptedFor(shape, mutation, lang);
            CodeMutation? decoy = shape.Mutations.Where(m => bad.Sites[m.Key] != line && !accepted.Contains(m.Category)).OrderBy(m => m.Key, StringComparer.Ordinal).FirstOrDefault();
            if (decoy == null) return null;
            string prompt = Prompt(bad, CodeBugPurposes.For(shape), input.Call(name), correct.Render(lang), actual.Render(lang));
            string reference = "Line " + line + " is the bug: `" + bad.Lines[line - 1].Trim() + "` should be `" + good.Lines[line - 1].Trim() + "`.\nANSWER: " + line + "\nCATEGORY: " + mutation.Category;
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            c.Parameters["mutation"] = mutation.Key;
            c.Parameters["category"] = mutation.Category;
            CaseKit.Grader(c, "checker", CaseKit.Plain("line", null, CaseKit.I(line)));
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("category", "CATEGORY", accepted));
            int decoyLine = bad.Sites[decoy.Key];
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "Line " + decoyLine + " looks wrong.\nANSWER: " + decoyLine + "\nCATEGORY: " + decoy.Category);
            return c;
        }

        private static CaseInstance? Control(GeneratorContext context, ICodeFunctionShape shape, CodeLanguageEnum lang, string name, CodeInput input, CodeValue correct)
        {
            CodeFunction good = shape.Write(lang, name, null);
            CodeMutation? lure = null;
            long wrong = 0;
            foreach (CodeMutation m in context.Random.Shuffle(shape.Mutations))
            {
                CodeValue v = shape.Run(input, m.Key);
                if (v.Integer == null || v.SameAs(correct)) continue;
                lure = m;
                wrong = v.Integer.Value;
                break;
            }
            if (lure == null) return null;
            string prompt = Prompt(good, CodeBugPurposes.For(shape), input.Call(name), CaseKit.I(wrong), correct.Render(lang));
            string reference = "The function is correct: for this input it returns " + correct.Render(lang) + ", so the test's expected value " + wrong + " is wrong.\nANSWER: NONE\nEXPECTED: " + correct.Render(lang);
            CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
            c.Parameters["lure"] = lure.Key;
            CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("none", null, "NONE"));
            CaseKit.Grader(c, "checker", CaseKit.Plain("expected", "EXPECTED", correct.Render(lang)));
            int line = good.Sites[lure.Key];
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "Line " + line + " must be the bug.\nANSWER: " + line + "\nCATEGORY: " + lure.Category);
            return c;
        }
    }
}

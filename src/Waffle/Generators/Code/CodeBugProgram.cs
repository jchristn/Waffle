namespace Waffle.Generators.Code
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Text;

    /// <summary>
    /// The longer programs of code.bug and code.bug.none, levels 2 to 5: 2 to 8 functions that pass a list on, each with a sentence that
    /// says what it must do, and a test of the whole.
    /// </summary>
    internal static class CodeBugProgram
    {
        private static readonly int[] _Parts = new int[] { 1, 3, 5, 7 };

        internal static CaseInstance Build(GeneratorContext context, bool planted, int level)
        {
            int parts = _Parts[level - 2];
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                CodeLanguageEnum language = CodeText.PickLanguage(context.Random);
                List<CodeBugPart> chosen = context.Random.Sample(CodeBugParts.All(context.Random), parts).Append(CodeBugParts.Last()).ToList();
                string entry = context.Random.Pick(new string[] { "grade", "assess", "final_value", "summarize", "rate_all" });
                List<string> main = new List<string> { "def " + entry + "(values):" };
                for (int i = 0; i < parts; i++) main.Add("    values = " + chosen[i].Name + "(values)");
                main.Add("    return weigh(values)");
                // The functions stand in the order of their names, so that the order says nothing about the calls.
                List<string> lines = new List<string>();
                foreach (CodeBugPart p in chosen.OrderBy(p => p.Name, StringComparer.Ordinal))
                {
                    lines.AddRange(p.Lines);
                    lines.Add("");
                    lines.Add("");
                }
                lines.AddRange(main);
                CodeBugPart guilty = context.Random.Pick(chosen);
                string[] slip = context.Random.Pick(guilty.Slips);
                SketchProgram good = new SketchProgram(lines);
                int source = Line(lines, guilty, slip);
                SketchProgram bad = good.With(new SketchEdit(source, lines[source - 1].Trim().Replace(slip[0], slip[1], StringComparison.Ordinal)));
                List<long> input = Enumerable.Range(0, context.Random.Range(7, 9)).Select(i => (long)context.Random.Range(2, 40)).ToList();
                // Equal neighbours and values that come again reach the special cases of the functions.
                input[3] = input[2];
                input[^1] = input[1];
                long? right = good.Number(entry, input.Select(v => (object)v).ToList());
                long? wrong = bad.Number(entry, input.Select(v => (object)v).ToList());
                if (right == null || wrong == null || right == wrong || right < 0 || wrong < 0) continue;

                SketchListing shown = (planted ? bad : good).Listing(language);
                CodeFunction f = new CodeFunction { Name = entry, Language = language, Lines = shown.Lines };
                int line = shown.LineOf(source);
                string[] categories = slip[2].Split(',');
                StringBuilder purpose = new StringBuilder("These are its functions:\n");
                foreach (CodeBugPart p in chosen.OrderBy(p => p.Name, StringComparer.Ordinal)) purpose.Append("\n- `").Append(p.Name).Append("(xs)` ").Append(p.Purpose);
                purpose.Append("\n- `").Append(entry).Append("(values)` calls ").Append(CaseKit.Series(chosen.Select(p => "`" + p.Name + "`").ToList())).Append(" in this order. Each gets the result of the one before.");
                string names = CodeText.LanguageName(language);
                string prompt = "A test of this " + names + " program fails. " + purpose + "\n\n" + CodeText.Fence(language, f.Numbered()) + "\n\nTest: `" + CodeText.Identifier(language, entry) + "(" + CodeText.List(input) + ")` should return " + (planted ? right : wrong) + ", but it returns " + (planted ? wrong : right) + ".\n\n"
                    + "Either exactly one line of the program has a bug, or the program does what the sentences say and the test expects the wrong value. Decide which.\n"
                    + "- If a line has the bug, end with two lines: ANSWER: <line number> and CATEGORY: <one of " + String.Join(", ", CodeBugCategories.All) + ">.\n"
                    + "- If the program is correct, end with two lines: ANSWER: NONE and EXPECTED: <the value the program really returns for this input>.\n\nThe categories:\n" + CodeBugCategories.Explained();
                if (language != CodeLanguageEnum.Python) foreach (CodeBugPart p in CodeBugParts.All(context.Random).Append(CodeBugParts.Last())) prompt = prompt.Replace("`" + p.Name, "`" + CodeText.Identifier(language, p.Name), StringComparison.Ordinal);
                if (language != CodeLanguageEnum.Python) prompt = prompt.Replace("`" + entry + "(", "`" + CodeText.Identifier(language, entry) + "(", StringComparison.Ordinal);

                string reference = planted
                    ? "Line " + line + " is the bug: `" + shown.Lines[line - 1].Trim() + "` should be `" + good.Listing(language).Lines[line - 1].Trim() + "`.\nANSWER: " + line + "\nCATEGORY: " + categories[0]
                    : "The program is correct: for this input it returns " + right + ", so the test's expected value " + wrong + " is wrong.\nANSWER: NONE\nEXPECTED: " + right;
                CaseInstance c = CaseKit.Single(context, null, null, prompt, reference);
                c.Parameters[planted ? "category" : "lure"] = categories[0];
                c.Parameters["language"] = CodeText.FenceTag(language);
                c.Parameters["shape"] = guilty.Name;
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["lines"] = CaseKit.I(shown.Lines.Count);
                if (planted)
                {
                    CaseKit.Grader(c, "checker", CaseKit.Plain("line", null, CaseKit.I(line)));
                    CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("category", "CATEGORY", categories.SelectMany(CodeBugCategories.Accepted).ToArray()));
                    string other = CodeBugCategories.All.First(k => !categories.Contains(k));
                    CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "The last line looks wrong.\nANSWER: " + shown.Lines.Count + "\nCATEGORY: " + other);
                }
                else
                {
                    CaseKit.Grader(c, "exactAnswer", CaseKit.Exact("none", null, "NONE"));
                    CaseKit.Grader(c, "checker", CaseKit.Plain("expected", "EXPECTED", CaseKit.I(right.Value)));
                    CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "Line " + line + " must be the bug.\nANSWER: " + line + "\nCATEGORY: " + categories[0]);
                }
                return c;
            }
            throw new InvalidOperationException("code.bug: no suitable program found.");
        }

        // The line of a function that holds the text of a mistake.
        private static int Line(List<string> lines, CodeBugPart part, string[] slip)
        {
            int start = lines.IndexOf(part.Lines[0]);
            return lines.FindIndex(start, l => l.Contains(slip[0], StringComparison.Ordinal)) + 1;
        }
    }
}

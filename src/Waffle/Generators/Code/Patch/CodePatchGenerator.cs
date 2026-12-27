namespace Waffle.Generators.Code.Patch
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Code.Sketch;
    using Waffle.Generators.Text;

    /// <summary>
    /// code.patch and code.patch.none: a function with one bug, what it must return, four tests of which one fails, and
    /// four patches. One patch special-cases the failing input, one makes the failing test pass and breaks another test,
    /// and one leaves the failing test failing. With option fixable (default true) the fourth patch is right; with false it
    /// leaves the failing test failing too, and the answer is NONE. The second answer is the test that a patch breaks.
    /// Known-flaw hint: the special case.
    /// </summary>
    public class CodePatchGenerator : ICaseGenerator
    {
        private const int _Inputs = 40;

        /// <inheritdoc />
        public string Name
        {
            get { return "codePatch"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            bool fixable = context.GetBool("fixable", true);
            PatchShape shape = context.Random.Pick(PatchShapes.All);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                CaseInstance? c = Build(context, shape, fixable);
                if (c != null) return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("code.patch: no suitable function found.");
        }

        private static CaseInstance? Build(GeneratorContext context, PatchShape shape, bool fixable)
        {
            CodeLanguageEnum language = CodeText.PickLanguage(context.Random);
            string name = context.Random.Pick(shape.Names);
            SketchEdit bug = context.Random.Pick(shape.Edits);
            SketchProgram good = shape.Program(name);
            SketchProgram bad = good.With(bug);
            List<CodeInput> inputs = new List<CodeInput>();
            for (int i = 0; i < _Inputs; i++) inputs.Add(shape.RandomInput(context.Random));
            List<long?> expected = Results(good, name, inputs);
            List<long?> actual = Results(bad, name, inputs);
            List<int> failing = Where(i => actual[i] != null && actual[i] != expected[i]);
            List<int> passing = Where(i => actual[i] == expected[i]);
            // A second failing input proves that a special case for the first one is no fix.
            if (failing.Count < 2 || passing.Count < 3) return null;
            int fail = context.Random.Pick(failing);
            if (failing.All(i => inputs[i].Call(name) == inputs[fail].Call(name))) return null;

            CodePatchOption? tempting = null;
            List<CodePatchOption> useless = new List<CodePatchOption>();
            List<SketchEdit> others = context.Random.Shuffle(shape.Edits.Where(e => e.Line != bug.Line || e.Text != bug.Text));
            // In the control, a second wrong try at the line of the bug stands where the right patch would.
            if (!fixable) others = others.Where(e => e.Line == bug.Line).Concat(others.Where(e => e.Line != bug.Line)).ToList();
            foreach (SketchEdit e in others)
            {
                if (tempting != null && useless.Count > (fixable ? 0 : 1)) break;
                SketchProgram patched = bad.With(e);
                long? now = Result(patched, name, inputs[fail]);
                if (now == null || (now == expected[fail] ? tempting != null : useless.Count > (fixable ? 0 : 1))) continue;
                CodePatchOption option = new CodePatchOption(CodePatchKindEnum.StillFails, patched, Results(patched, name, inputs));
                if (now != expected[fail])
                {
                    if (passing.Count(i => option.Results[i] == expected[i]) < passing.Count / 2) continue;
                    useless.Add(option);
                }
                else if (passing.Any(i => option.Results[i] != null && option.Results[i] != expected[i]))
                    tempting = new CodePatchOption(CodePatchKindEnum.BreaksTest, option.Program, option.Results);
            }
            if (tempting == null || useless.Count != (fixable ? 1 : 2)) return null;
            List<int> usable = passing.Where(i => useless.All(u => u.Results[i] == expected[i])).ToList();
            List<int> broken = usable.Where(i => tempting.Results[i] != null && tempting.Results[i] != expected[i]).ToList();
            List<int> kept = usable.Where(i => tempting.Results[i] == expected[i]).ToList();
            if (broken.Count < 1 || kept.Count < 2) return null;
            int breaks = context.Random.Pick(broken);
            List<int> tests = context.Random.Sample(kept, 2);
            tests.Add(breaks);
            tests.Add(fail);
            if (tests.Select(t => inputs[t].Call(name)).Distinct(StringComparer.Ordinal).Count() < 4 || tests.Select(t => expected[t]).Distinct().Count() < 3) return null;
            tests = context.Random.Shuffle(tests);

            SketchProgram special = bad.Insert(1,
                "    if values == " + CodeText.List(inputs[fail].Values) + " and " + shape.Parameter + " == " + CodeText.I(inputs[fail].Argument ?? 0) + ":",
                "        return " + CodeText.I(expected[fail]!.Value));
            List<CodePatchOption> options = new List<CodePatchOption>(useless) { tempting, new CodePatchOption(CodePatchKindEnum.SpecialCase, special, Results(special, name, inputs)) };
            if (fixable) options.Add(new CodePatchOption(CodePatchKindEnum.Right, good, expected));
            options = context.Random.Shuffle(options);

            string shown = CodeText.Identifier(language, name);
            string answer = fixable ? Letter(options, CodePatchKindEnum.Right) : "NONE";
            string breaksNumber = CodeText.I(tests.IndexOf(breaks) + 1);
            string lure = Letter(options, CodePatchKindEnum.SpecialCase);
            StringBuilder sb = new StringBuilder();
            sb.Append("This ").Append(CodeText.LanguageName(language)).Append(" function has a bug.\n\n").Append(CodeText.Fence(language, Numbered(bad.Listing(language).Lines)));
            sb.Append("\n\n`").Append(shown).Append('(').Append("values, ").Append(shape.Parameter).Append(")` must return ").Append(shape.Purpose).Append(". `values` is a list of whole numbers above 0, and `").Append(shape.Parameter).Append("` is a whole number above 0.\n\nTests:\n");
            for (int i = 0; i < tests.Count; i++)
            {
                int t = tests[i];
                sb.Append(i + 1).Append(". `").Append(inputs[t].Call(shown)).Append("` must return ").Append(CodeText.I(expected[t]!.Value));
                sb.Append(t == fail ? ". It returns " + CodeText.I(actual[t]!.Value) + " now, so this test fails.\n" : ". This test passes now.\n");
            }
            sb.Append("\nFour patches are proposed. Each one is applied alone, to the function above.\n");
            for (int i = 0; i < options.Count; i++) sb.Append("\nPatch ").Append((char)('A' + i)).Append(": ").Append(Change(bad, options[i].Program, language));
            sb.Append("\nWhich patch makes the function right for every allowed input, not only for these tests? It is possible that none does. ");
            sb.Append("Also, exactly one of the four patches makes a test fail that passes now. Which test is it?\n\n");
            sb.Append("End with two lines: ANSWER: <A, B, C, D or NONE> and BREAKS: <number of the test>.");

            string reference = (fixable ? "Patch " + answer + " restores the rule for every input." : "Every patch leaves the function wrong for some input.") +
                " Patch " + Letter(options, CodePatchKindEnum.BreaksTest) + " makes test " + breaksNumber + " fail, and patch " + lure + " only knows the input of the failing test.\nANSWER: " + answer + "\nBREAKS: " + breaksNumber;
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), reference);
            c.Parameters["language"] = CodeText.FenceTag(language);
            c.Parameters["shape"] = shape.Id;
            CaseKit.Grader(c, "exactAnswer",
                CaseKit.Exact("patch", null, fixable ? new string[] { answer, "Patch " + answer } : new string[] { "NONE", "None of them" }),
                CaseKit.Exact("breaks", "BREAKS", breaksNumber, "Test " + breaksNumber));
            string other = CodeText.I(tests.IndexOf(fail) + 1);
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "Patch " + lure + " returns the expected value for the failing test.\nANSWER: " + lure + "\nBREAKS: " + other);
            return c;
        }

        private static List<int> Where(Func<int, bool> condition)
        {
            return Enumerable.Range(0, _Inputs).Where(condition).ToList();
        }

        private static List<long?> Results(SketchProgram program, string name, List<CodeInput> inputs)
        {
            return inputs.Select(i => Result(program, name, i)).ToList();
        }

        private static long? Result(SketchProgram program, string name, CodeInput input)
        {
            return program.Number(name, input.Values.Select(v => (object)v).ToList(), input.Argument ?? 0);
        }

        private static string Letter(List<CodePatchOption> options, CodePatchKindEnum kind)
        {
            return ((char)('A' + options.FindIndex(o => o.Kind == kind))).ToString();
        }

        private static string Numbered(List<string> lines)
        {
            return new CodeFunction { Lines = lines }.Numbered();
        }

        private static string Change(SketchProgram before, SketchProgram after, CodeLanguageEnum language)
        {
            List<string> a = before.Listing(language).Lines;
            List<string> b = after.Listing(language).Lines;
            int first = Enumerable.Range(0, a.Count).First(i => a[i] != b[i]);
            if (a.Count != b.Count) return "insert after line " + first + "\n" + CodeText.Fence(language, String.Join("\n", b.Skip(first).Take(b.Count - a.Count)) + "\n") + "\n";
            if (Enumerable.Range(0, a.Count).Count(i => a[i] != b[i]) != 1) throw new InvalidOperationException("code.patch: a patch must change one line.");
            return "replace line " + (first + 1) + " with\n" + CodeText.Fence(language, b[first] + "\n") + "\n";
        }
    }
}

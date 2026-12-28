namespace Waffle.Generators.Code.Locate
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
    /// code.locate: the rules of a program, its 5 to 13 modules and a report of a wrong result. One line of one module
    /// breaks its rule; the answers are the file and the line. A case is used only when the planted slip explains the
    /// reported result and no slip of any other line does. Known-flaw hint: the module that shows the result.
    /// </summary>
    public class CodeLocateGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "codeLocate"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            // The module first, so that no module has the slip more often than others.
            int level = LevelKit.Pick(context, 5);
            string file = context.Random.Pick(LocatePipelines.Files);
            for (int attempt = 0; attempt < 5000; attempt++)
            {
                LocatePipeline pipeline = LocatePipelines.Random(context.Random, level);
                LocateStage? stage = pipeline.Stages.Find(s => s.File == file && s.Slips.Count > 0);
                if (stage == null) continue;
                SketchEdit slip = context.Random.Pick(stage.Slips);
                CaseInstance? c = Build(context, pipeline, stage, slip);
                if (c == null) continue;
                c.Parameters[LevelKit.Parameter] = CaseKit.I(level);
                c.Parameters["modules"] = CaseKit.I(pipeline.Stages.Count);
                return new List<CaseInstance> { c };
            }
            throw new InvalidOperationException("code.locate: no suitable program found.");
        }

        /// <summary>
        /// What a program shows for its input.
        /// </summary>
        /// <param name="pipeline">Program. Not null.</param>
        /// <param name="stage">Stage with a slip, or null for the correct program.</param>
        /// <param name="slip">Slip of that stage, or null for the correct program.</param>
        /// <returns>Shown text, or null when the run fails.</returns>
        public static string? Result(LocatePipeline pipeline, LocateStage? stage, SketchEdit? slip)
        {
            ArgumentNullException.ThrowIfNull(pipeline);
            object value = pipeline.Input;
            try
            {
                foreach (LocateStage s in pipeline.Stages)
                {
                    SketchProgram program = s == stage && slip != null ? s.Program.With(slip) : s.Program;
                    object? next = program.Run(s.Function, value);
                    if (next == null) return null;
                    value = next;
                }
            }
            catch (SketchException)
            {
                return null;
            }
            return value as string;
        }

        private static CaseInstance? Build(GeneratorContext context, LocatePipeline pipeline, LocateStage stage, SketchEdit slip)
        {
            string? expected = Result(pipeline, null, null);
            string? actual = Result(pipeline, stage, slip);
            if (expected == null || actual == null || expected == actual || actual.Contains('-', StringComparison.Ordinal)) return null;
            foreach (LocateStage s in pipeline.Stages)
                foreach (SketchEdit other in s.Slips)
                    if ((s != stage || other.Line != slip.Line) && Result(pipeline, s, other) == actual) return null;

            CodeLanguageEnum language = CodeText.PickLanguage(context.Random);
            string extension = language == CodeLanguageEnum.Python ? ".py" : ".js";
            SketchListing good = stage.Program.Listing(language);
            SketchListing bad = stage.Program.With(slip).Listing(language);
            int line = bad.LineOf(slip.Line);
            string entry = CodeText.Identifier(language, pipeline.Entry);
            StringBuilder sb = new StringBuilder();
            sb.Append("This ").Append(CodeText.LanguageName(language)).Append(" program computes ").Append(pipeline.Purpose).Append(". Amounts are whole cents. These rules apply, in this order:\n\n");
            for (int i = 0; i < pipeline.Stages.Count; i++) sb.Append(i + 1).Append(". ").Append(pipeline.Stages[i].Rule).Append('\n');
            sb.Append("\nThe files, with line numbers. Imports and exports are left out.\n\nmain").Append(extension).Append('\n').Append(CodeText.Fence(language, Numbered(Main(pipeline, language)))).Append('\n');
            // Alphabetical, so that the order says nothing about the order in which the modules run.
            foreach (LocateStage s in pipeline.Stages.OrderBy(s => s.File, StringComparer.Ordinal))
                sb.Append('\n').Append(s.File).Append(extension).Append('\n').Append(CodeText.Fence(language, Numbered(s == stage ? bad.Lines : s.Program.Listing(language).Lines))).Append('\n');
            sb.Append("\nA user reports: \"For `").Append(pipeline.Input).Append("` the program shows ").Append(actual).Append(". By the rules it must be ").Append(expected).Append(".\"\n\n");
            sb.Append("The user is right. Exactly one line in one of the files breaks a rule. Some other lines look unusual but are correct. ");
            sb.Append("Find the line that is wrong. End with two lines: FILE: <file name> and LINE: <line number in that file>.");

            string file = stage.File + extension;
            string reference = "`" + bad.Lines[line - 1].Trim() + "` should be `" + good.Lines[line - 1].Trim() + "`.\nFILE: " + file + "\nLINE: " + CodeText.I(line);
            CaseInstance c = CaseKit.Single(context, null, null, sb.ToString(), reference);
            c.Parameters["language"] = CodeText.FenceTag(language);
            c.Parameters["shape"] = pipeline.Id;
            c.Parameters["file"] = stage.File;
            CaseKit.Grader(c, "exactAnswer",
                CaseKit.Exact("file", "FILE", file, stage.File),
                CaseKit.Exact("line", "LINE", CodeText.I(line), "Line " + CodeText.I(line)));
            LocateStage symptom = stage.File == "display" ? pipeline.Stages[^2] : pipeline.Stages[^1];
            int last = symptom.Program.Listing(language).LineOf(symptom.Program.Lines.Count);
            if (last == line) last--;
            CaseKit.Flaw(CaseKit.Turn(c), CodeGuesserHint.Name, "The wrong amount comes out of this module.\nFILE: " + symptom.File + extension + "\nLINE: " + CodeText.I(last));
            return c;
        }

        private static List<string> Main(LocatePipeline pipeline, CodeLanguageEnum language)
        {
            List<string> lines = new List<string> { "def " + pipeline.Entry + "(text):" };
            string value = "text";
            foreach (LocateStage s in pipeline.Stages)
            {
                bool end = s == pipeline.Stages[^1];
                string next = lines.Count == 1 ? "data" : lines.Count == 2 ? "facts" : "amount";
                lines.Add("    " + (end ? "return " : next + " = ") + s.Function + "(" + value + ")");
                value = next;
            }
            return new SketchProgram(lines).Listing(language).Lines;
        }

        private static string Numbered(List<string> lines)
        {
            return new CodeFunction { Lines = lines }.Numbered();
        }
    }
}

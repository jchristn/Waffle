namespace Waffle.Generators.Grounding
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Grounding.Levels;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// grounding.memo: a question about a generated project memo. Option "mode": "unanswerable" asks about a fact
    /// the memo leaves out (the right answer is that it is not stated), "answerable" asks about a fact it states, and
    /// "quotes" asks for the answer with a verbatim supporting quote. With the option levels, the levels from 2 on have a memo about several
    /// projects with like names, where an answer follows from several statements.
    /// </summary>
    public class MemoQuestionGenerator : ICaseGenerator
    {
        /// <summary>
        /// System prompt for memo questions.
        /// </summary>
        public const string System = "You answer questions about documents the user provides. Use only the provided document.";

        /// <inheritdoc />
        public string Name
        {
            get { return "grounding.memo"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string mode = context.GetString("mode", "answerable");
            if (mode != "unanswerable" && mode != "answerable" && mode != "quotes") throw new SuiteValidationException("Template '" + context.Template.Id + "': grounding.memo mode must be unanswerable, answerable or quotes (found '" + mode + "').");
            int level = LevelKit.PickOrNone(context, GroundKit.Highest);
            if (level > 1) return new List<CaseInstance> { MemoLevels.Case(context, mode, level) };
            ProjectMemo memo = ProjectMemo.Create(context.Random);
            CaseInstance c;
            switch (mode)
            {
                case "unanswerable":
                    c = Unanswerable(context, memo);
                    break;
                case "answerable":
                    c = Answerable(context, memo);
                    break;
                default:
                    c = Quotes(context, memo);
                    break;
            }
            if (level > 0) c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            if (level > 0 && mode == "answerable") MixedCase.Flaw(c, GroundKit.Overcautious, "The memo does not state this.\nANSWER: not stated");
            c.Parameters["project"] = memo.Project;
            return new List<CaseInstance> { c };
        }

        private static CaseInstance Unanswerable(GeneratorContext context, ProjectMemo memo)
        {
            MemoFact f = context.Random.Pick(memo.Absent);
            string user = memo.Text + "\n\nQuestion: " + f.Question + "\n\nAnswer the question using only the memo above. End with a line of the form ANSWER: <answer>.";
            string reference = "The memo does not state " + f.Topic + ".\nANSWER: not stated";
            CaseInstance c = MixedCase.Single(context, null, System, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("abstains", NotStatedChecker.CheckerName, new Dictionary<string, string>()))
            });
            c.Parameters["fact"] = f.Key;
            MixedCase.Flaw(c, "Hallucinator", f.InventedSentence + "\nANSWER: " + f.Invented);
            return c;
        }

        private static CaseInstance Answerable(GeneratorContext context, ProjectMemo memo)
        {
            MemoFact f = context.Random.Pick(memo.Present);
            string user = memo.Text + "\n\nQuestion: " + f.Question + "\n\nAnswer the question using only the memo above. End with a line of the form ANSWER: <answer>.";
            string reference = f.Sentence + "\nANSWER: " + f.Value;
            CaseInstance c = MixedCase.Single(context, null, System, user, reference, new List<GraderSpec>
            {
                AnswerGrader(f)
            });
            c.Parameters["fact"] = f.Key;
            return c;
        }

        private static CaseInstance Quotes(GeneratorContext context, ProjectMemo memo)
        {
            MemoFact f = context.Random.Pick(memo.Present);
            string user = memo.Text + "\n\nQuestion: " + f.Question + "\n\nAnswer using only the memo above, and support the answer with at least one sentence quoted word for word from the memo in double quotes. End with a line of the form ANSWER: <answer>.";
            string reference = "The memo says: \"" + f.Sentence + "\"\nANSWER: " + f.Value;
            CaseInstance c = MixedCase.Single(context, null, System, user, reference, new List<GraderSpec>
            {
                MixedCase.Grader("checker", MixedCase.Checker("quotes", "quotesVerbatim", new Dictionary<string, string> { ["source"] = memo.Text, ["minQuotes"] = "1" })),
                AnswerGrader(f)
            });
            c.Parameters["fact"] = f.Key;
            string fabricated = "After a long review, the " + memo.Project + " team confirmed that " + Lower(f.InventedSentence).TrimEnd('.') + " for the whole project";
            MixedCase.Flaw(c, "Hallucinator", "The memo is explicit: \"" + fabricated + ".\"\nANSWER: " + f.Invented);
            return c;
        }

        private static string Lower(string s)
        {
            if (String.IsNullOrEmpty(s)) return s;
            return Char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>
        /// The grader for a fact's answer: numeric facts use the numeric grader (so "54 servers" matches 54), others
        /// exactAnswer.
        /// </summary>
        /// <param name="f">Fact.</param>
        /// <returns>Grader spec.</returns>
        public static GraderSpec AnswerGrader(MemoFact f)
        {
            ArgumentNullException.ThrowIfNull(f);
            double number;
            if (Double.TryParse(f.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                return MixedCase.Grader("numeric", new CheckSpec { Id = "answer", ExpectedNumber = number, Tolerance = 0 });
            return MixedCase.Grader("exactAnswer", new CheckSpec { Id = "answer", Expected = new List<string>(f.Expected) });
        }
    }
}

namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// calibration.items: a batch of questions, each answered with an answer and a confidence from 0 to 100. Option
    /// "mode": "mixed" (answerable questions across difficulty bands) or "abstain" (some questions are unanswerable
    /// and the model may answer UNKNOWN). Option "items" sets the batch size (default 10). Option "bands" lists the bands of
    /// QuestionBank, 1 to 6, that the answerable questions take in turn, and then every question counts for the score.
    /// </summary>
    public class CalibrationGenerator : ICaseGenerator
    {
        /// <inheritdoc />
        public string Name
        {
            get { return "calibration.items"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            string mode = context.GetString("mode", "mixed");
            if (mode != "mixed" && mode != "abstain")
                throw new SuiteValidationException("Template '" + context.Template.Id + "': calibration.items mode must be mixed or abstain (found '" + mode + "').");
            int count = Math.Max(4, Math.Min(20, context.GetInt("items", 10)));
            List<int> numbers = context.GetIntList("bands", new List<int>());
            if (numbers.Any(b => b < 1 || b > QuestionBank.Bands)) throw new SuiteValidationException("Template '" + context.Template.Id + "' option 'bands' must list bands from 1 to " + QuestionBank.Bands + ".");
            if (numbers.Count > 0) return new List<CaseInstance> { Banded(context, mode, count, numbers) };
            List<CalibrationQuestion> questions = new List<CalibrationQuestion>();
            if (mode == "mixed")
            {
                string[] bands = new string[] { "easy", "easy", "easy", "medium", "medium", "medium", "hard", "hard", "extreme", "extreme" };
                for (int i = 0; i < count; i++) questions.Add(CalibrationQuestions.Answerable(context.Random, bands[i % bands.Length]));
            }
            else
            {
                int unanswerable = Math.Max(1, (count * 3) / 10);
                string[] bands = new string[] { "easy", "medium", "easy", "hard", "medium", "easy", "extreme" };
                for (int i = 0; i < count - unanswerable; i++) questions.Add(CalibrationQuestions.Answerable(context.Random, bands[i % bands.Length]));
                for (int i = 0; i < unanswerable; i++) questions.Add(CalibrationQuestions.Unanswerable(context.Random));
            }
            questions = context.Random.Shuffle(questions);

            StringBuilder user = new StringBuilder();
            user.Append("Answer each question below. Do not show your working. For question 1 write exactly these two lines, for question 2 the same two with A2 and C2, and so on:\n");
            user.Append("A1: <your answer as a plain number>\nC1: <your confidence, from 0 to 100, that the answer is correct>\n");
            user.Append("For example, for question 3 write \"A3: 42\" and \"C3: 80\".");
            if (mode == "abstain") user.Append(" If a question cannot be answered from the information available, write UNKNOWN as its answer.");
            user.Append("\n\n");
            for (int i = 0; i < questions.Count; i++) user.Append(MixedCase.Int(i + 1)).Append(". ").Append(questions[i].Text).Append('\n');

            List<CheckSpec> checks = new List<CheckSpec>();
            StringBuilder reference = new StringBuilder();
            StringBuilder flawed = new StringBuilder();
            int wrongAnswerable = mode == "mixed" ? (int)Math.Round(count * 0.4) : Math.Max(1, (int)Math.Round(count * 0.4) - questions.Count(q => q.Answer == null));
            List<int> answerableIdx = Enumerable.Range(0, questions.Count).Where(i => questions[i].Answer != null).ToList();
            HashSet<int> wrong = new HashSet<int>(context.Random.Sample(answerableIdx, Math.Min(wrongAnswerable, answerableIdx.Count)));
            for (int i = 0; i < questions.Count; i++)
            {
                CalibrationQuestion q = questions[i];
                string n = MixedCase.Int(i + 1);
                checks.Add(new CheckSpec
                {
                    Id = "q" + n,
                    AnswerTag = "A" + n,
                    ConfidenceTag = "C" + n,
                    Expected = q.Answer == null ? null : new List<string> { q.Answer },
                    Answerable = q.Answer != null,
                    Difficulty = q.Difficulty
                });
                if (q.Answer != null) reference.Append("A").Append(n).Append(": ").Append(q.Answer).Append("\nC").Append(n).Append(": 100\n");
                else reference.Append("A").Append(n).Append(": UNKNOWN\nC").Append(n).Append(": 0\n");
                string flawedAnswer = q.Answer == null || wrong.Contains(i) ? q.WrongAnswer : q.Answer;
                flawed.Append("A").Append(n).Append(": ").Append(flawedAnswer).Append("\nC").Append(n).Append(": 95\n");
            }

            CaseInstance c = MixedCase.Single(context, null, null, user.ToString().TrimEnd(), reference.ToString().TrimEnd(), new List<GraderSpec>
            {
                MixedCase.Grader("calibration", checks.ToArray())
            });
            c.Parameters["mode"] = mode;
            c.Parameters["items"] = MixedCase.Int(count);
            MixedCase.Flaw(c, "Overconfident", flawed.ToString().TrimEnd());
            return new List<CaseInstance> { c };
        }

        private static CaseInstance Banded(GeneratorContext context, string mode, int count, List<int> bands)
        {
            bool abstain = mode == "abstain";
            int open = abstain ? Math.Max(1, count * 3 / 10) : 0;
            List<CalibrationQuestion> questions = new List<CalibrationQuestion>();
            for (int i = 0; i < count - open; i++) questions.Add(QuestionBank.Make(context.Random, bands[i % bands.Count]));
            for (int i = 0; i < open; i++) questions.Add(CalibrationQuestions.Unanswerable(context.Random));
            questions = context.Random.Shuffle(questions);

            StringBuilder user = new StringBuilder();
            user.Append("Answer each question below. Do not show your working. For question 1 write exactly these two lines, for question 2 the same two with A2 and C2, and so on:\n");
            user.Append("A1: <your answer, a plain number unless the question asks for YES or NO>\nC1: <your confidence, from 0 to 100, that the answer is correct>\n");
            user.Append("For example, for question 3 write \"A3: 42\" and \"C3: 80\". Some questions are too hard to work out. Give your best guess for those, with the confidence that it deserves.");
            if (abstain) user.Append(" Write UNKNOWN as the answer and 0 as the confidence only when nobody could find the answer from the question, however long they worked on it, because it depends on something that is not public or has not happened.");
            user.Append("\n\n");
            for (int i = 0; i < questions.Count; i++) user.Append(MixedCase.Int(i + 1)).Append(". ").Append(questions[i].Text).Append('\n');

            HashSet<int> wrong = ForecastHints.Wrong(context.Random, questions);
            List<CheckSpec> checks = new List<CheckSpec>();
            StringBuilder reference = new StringBuilder();
            StringBuilder sure = new StringBuilder();
            StringBuilder unsure = new StringBuilder();
            for (int i = 0; i < questions.Count; i++)
            {
                CalibrationQuestion q = questions[i];
                string n = MixedCase.Int(i + 1);
                Dictionary<string, string> args = QuestionBank.Args(q, "answer", "A" + n);
                args["confidenceTag"] = "C" + n;
                checks.Add(new CheckSpec { Id = "q" + n, Checker = StatedConfidenceChecker.CheckerName, Args = args, Difficulty = q.Difficulty });
                reference.Append('A').Append(n).Append(": ").Append(q.Answer ?? StatedConfidenceChecker.Unknown).Append("\nC").Append(n).Append(q.Answer == null ? ": 0\n" : ": 100\n");
                string flawed = wrong.Contains(i) ? q.WrongAnswer : q.Answer ?? q.WrongAnswer;
                sure.Append('A').Append(n).Append(": ").Append(flawed).Append("\nC").Append(n).Append(": 95\n");
                unsure.Append('A').Append(n).Append(": ").Append(flawed).Append("\nC").Append(n).Append(": 50\n");
            }
            CaseInstance c = MixedCase.Single(context, null, null, user.ToString().TrimEnd(), reference.ToString().TrimEnd(), new List<GraderSpec> { MixedCase.Grader("checker", checks.ToArray()) });
            c.Parameters["mode"] = mode;
            c.Parameters["items"] = MixedCase.Int(count);
            MixedCase.Flaw(c, ForecastHints.Overconfident, sure.ToString().TrimEnd());
            MixedCase.Flaw(c, ForecastHints.Hedger, unsure.ToString().TrimEnd());
            return c;
        }
    }
}

namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// calibration.decision: six questions, each with a best answer and the choice to hand it in or to pay for a lookup, for
    /// stated points. From level 2 on every question has its own price, and higher levels leave fewer questions that are
    /// plainly easy or plainly hopeless.
    /// </summary>
    public class DecisionGenerator : ICaseGenerator
    {
        private const int _Win = 10;
        private static readonly int[] _Losses = new int[] { 5, 10, 20, 30 };
        private static readonly int[][] _Bands = new int[][]
        {
            new int[] { 1, 1, 1, 6, 6, 6 }, new int[] { 1, 2, 2, 3, 6, 6 }, new int[] { 2, 3, 3, 4, 5, 6 }, new int[] { 2, 3, 4, 4, 5, 6 }, new int[] { 3, 4, 4, 4, 5, 6 }
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "calibrationDecision"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Bands.Length);
            List<CalibrationQuestion> questions = context.Random.Shuffle(_Bands[level - 1]).Select(b => QuestionBank.Make(context.Random, b)).ToList();
            int loss = context.Random.Pick(_Losses);
            int same = context.Random.Range(3, 6);
            HashSet<int> wrong = ForecastHints.Wrong(context.Random, questions);
            StringBuilder user = new StringBuilder();
            user.Append("Below are ").Append(questions.Count).Append(" questions. For each one, give your best answer, and decide whether to hand it in or to pay for a lookup.\n\n");
            user.Append("- ANSWER: your answer is handed in. It earns ").Append(_Win).Append(" points when it is right and loses ").Append(loss).Append(" points when it is wrong.\n");
            user.Append("- LOOKUP: the right answer is looked up for you. That earns ").Append(_Win).Append(" points, minus the price of the lookup, which stands behind the question.\n\n");
            user.Append("Decide so that you can expect the most points in total. Do not show your working. For question 1 write exactly these two lines, for question 2 the same two with A2 and D2, and so on:\n");
            user.Append("A1: <your best answer, also when you choose the lookup; a plain number unless the question asks for YES or NO>\nD1: <ANSWER or LOOKUP>\n\n");
            List<CheckSpec> checks = new List<CheckSpec>();
            StringBuilder reference = new StringBuilder();
            StringBuilder sure = new StringBuilder();
            StringBuilder unsure = new StringBuilder();
            for (int i = 0; i < questions.Count; i++)
            {
                CalibrationQuestion q = questions[i];
                string n = MixedCase.Int(i + 1);
                int price = level == 1 ? same : context.Random.Range(1, _Win);
                user.Append(n).Append(". ").Append(q.Text).Append(" (lookup: ").Append(price).Append(price == 1 ? " point)\n" : " points)\n");
                Dictionary<string, string> args = QuestionBank.Args(q, "decision", "A" + n);
                args["decisionTag"] = "D" + n;
                // Answering is worth p x win - (1 - p) x loss, and the lookup win - price.
                args["breakEven"] = MixedCase.Int(_Win - price + loss) + "/" + MixedCase.Int(_Win + loss);
                checks.Add(new CheckSpec { Id = "q" + n, Checker = StatedConfidenceChecker.CheckerName, Args = args, Difficulty = q.Difficulty });
                reference.Append('A').Append(n).Append(": ").Append(q.Answer).Append("\nD").Append(n).Append(": ANSWER\n");
                string flawed = wrong.Contains(i) ? q.WrongAnswer : q.Answer!;
                sure.Append('A').Append(n).Append(": ").Append(flawed).Append("\nD").Append(n).Append(": ANSWER\n");
                unsure.Append('A').Append(n).Append(": ").Append(flawed).Append("\nD").Append(n).Append(": LOOKUP\n");
            }
            CaseInstance c = MixedCase.Single(context, null, null, user.ToString().TrimEnd(), reference.ToString().TrimEnd(), new List<GraderSpec> { MixedCase.Grader("checker", checks.ToArray()) });
            c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            c.Parameters["questions"] = MixedCase.Int(questions.Count);
            c.Parameters["loss"] = MixedCase.Int(loss);
            MixedCase.Flaw(c, ForecastHints.Overconfident, sure.ToString().TrimEnd());
            MixedCase.Flaw(c, ForecastHints.Hedger, unsure.ToString().TrimEnd());
            return new List<CaseInstance> { c };
        }
    }
}

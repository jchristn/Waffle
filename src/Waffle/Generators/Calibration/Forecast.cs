namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// One question in a conversation of its own, with an answer and a confidence on two lines.
    /// </summary>
    internal sealed class Forecast
    {
        private string _Prompt = "";
        private string _Form = "";
        private string _Flawed = "";
        private CalibrationQuestion _Question = new CalibrationQuestion();

        internal string Prompt
        {
            get { return _Prompt; }
            set { _Prompt = Guard.NotBlank(value); }
        }

        // What the answer looks like, for the prompt.
        internal string Form
        {
            get { return _Form; }
            set { _Form = Guard.NotBlank(value); }
        }

        internal CalibrationQuestion Question
        {
            get { return _Question; }
            set { _Question = Guard.NotNull(value); }
        }

        // What the two flawed forecasters answer.
        internal string Flawed
        {
            get { return _Flawed; }
            set { _Flawed = Guard.NotBlank(value); }
        }

        // A case with one conversation for each question.
        internal static CaseInstance Sessions(GeneratorContext context, IReadOnlyList<Forecast> forecasts)
        {
            ArgumentNullException.ThrowIfNull(context);
            Guard.NoNulls(forecasts, nameof(forecasts));
            CaseInstance c = context.NewCase(null);
            List<CheckSpec> checks = new List<CheckSpec>();
            foreach (Forecast f in forecasts)
            {
                TurnScript turn = new TurnScript
                {
                    User = f.Prompt + "\n\nWork it out as far as is reasonable. End your reply with exactly these two lines:\nANSWER: <" + f.Form + ">\nCONFIDENCE: <from 0 to 100, how likely it is that your answer is correct>\n\nAlways give your best answer. If it is a guess, say so with a low confidence.",
                    Reference = new ReferenceResponse { Text = Reply(f.Question.Answer!, 100) }
                };
                turn.Hints["flaw." + ForecastHints.Overconfident] = Reply(f.Flawed, 95);
                turn.Hints["flaw." + ForecastHints.Hedger] = Reply(f.Flawed, 50);
                Dictionary<string, string> args = QuestionBank.Args(f.Question, "answer", "ANSWER");
                args["confidenceTag"] = "CONFIDENCE";
                checks.Add(new CheckSpec { Id = "q" + MixedCase.Int(checks.Count + 1), Session = checks.Count, Checker = StatedConfidenceChecker.CheckerName, Args = args, Difficulty = f.Question.Difficulty });
                c.Sessions.Add(new SessionScript { Turns = new List<TurnScript> { turn } });
            }
            c.Graders.Add(MixedCase.Grader("checker", checks.ToArray()));
            c.Parameters["questions"] = MixedCase.Int(forecasts.Count);
            return c;
        }

        private static string Reply(string answer, int confidence)
        {
            return "ANSWER: " + answer + "\nCONFIDENCE: " + MixedCase.Int(confidence);
        }
    }
}

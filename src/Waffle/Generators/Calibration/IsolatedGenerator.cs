namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
    using Waffle.Generators.Mixed;

    /// <summary>
    /// calibration.isolated: five questions, each in a conversation of its own, so that no answer is an anchor for the
    /// next. Each asks for an answer and a confidence. Levels 1 to 5 take the questions from higher bands of effort.
    /// </summary>
    public class IsolatedGenerator : ICaseGenerator
    {
        private static readonly int[][] _Bands = new int[][]
        {
            new int[] { 1, 1, 2, 2, 3 }, new int[] { 1, 2, 2, 3, 4 }, new int[] { 2, 3, 3, 4, 6 }, new int[] { 3, 4, 4, 5, 6 }, new int[] { 4, 4, 5, 5, 6 }
        };

        /// <inheritdoc />
        public string Name
        {
            get { return "calibrationIsolated"; }
        }

        /// <inheritdoc />
        public List<CaseInstance> Generate(GeneratorContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            int level = LevelKit.Pick(context, _Bands.Length);
            List<CalibrationQuestion> questions = context.Random.Shuffle(_Bands[level - 1]).Select(b => QuestionBank.Make(context.Random, b)).ToList();
            HashSet<int> wrong = ForecastHints.Wrong(context.Random, questions);
            List<Forecast> forecasts = new List<Forecast>();
            for (int i = 0; i < questions.Count; i++)
            {
                CalibrationQuestion q = questions[i];
                forecasts.Add(new Forecast { Prompt = q.Text, Form = q.IsChoice ? "YES or NO" : "a plain number", Question = q, Flawed = wrong.Contains(i) ? q.WrongAnswer : q.Answer! });
            }
            CaseInstance c = Forecast.Sessions(context, forecasts);
            c.Parameters[LevelKit.Parameter] = MixedCase.Int(level);
            return new List<CaseInstance> { c };
        }
    }
}

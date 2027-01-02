namespace Waffle.Generators.Calibration
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Hashing;

    /// <summary>
    /// What the two flawed forecasters have in common: both answer four of ten questions wrongly and say the same about every
    /// one. Overconfident is always sure at 95, and Hedger always says 50. Thread safe (stateless).
    /// </summary>
    internal static class ForecastHints
    {
        internal const string Overconfident = "Overconfident";
        internal const string Hedger = "Hedger";

        // Which questions a flawed forecaster answers wrongly: the ones that nobody can answer, and others up to four in ten.
        internal static HashSet<int> Wrong(SeededRandom random, IReadOnlyList<CalibrationQuestion> questions)
        {
            ArgumentNullException.ThrowIfNull(random);
            Guard.NoNulls(questions, nameof(questions));
            HashSet<int> ret = Enumerable.Range(0, questions.Count).Where(i => questions[i].Answer == null).ToHashSet();
            List<int> others = Enumerable.Range(0, questions.Count).Where(i => !ret.Contains(i)).ToList();
            int more = Math.Clamp((int)Math.Round(questions.Count * 0.4) - ret.Count, 1, Math.Max(1, others.Count));
            foreach (int i in random.Sample(others, Math.Min(more, others.Count))) ret.Add(i);
            return ret;
        }
    }
}

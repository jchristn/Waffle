namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// Reads forecasts and decisions from the check results of a trial. Everything the scorer needs is in the results
    /// themselves, so a stored report or a run in a database gives the same score as the run did. A result with a
    /// companion &lt;id&gt;.chance is a forecast against that chance, and one with &lt;id&gt;.breakEven is a decision. A
    /// result without one, as in reports before suite version 3, counts when the model answered and stated a confidence.
    /// Thread safe (stateless).
    /// </summary>
    public static class CalibrationReader
    {
        /// <summary>
        /// Ending of the id of a result whose confidence is the chance that the answer is right.
        /// </summary>
        public const string ChanceSuffix = ".chance";

        /// <summary>
        /// Ending of the id of a result whose confidence is the chance from which answering pays.
        /// </summary>
        public const string BreakEvenSuffix = ".breakEven";

        /// <summary>
        /// The forecasts of a trial.
        /// </summary>
        /// <param name="trial">Trial. Not null.</param>
        /// <param name="weight">Weight of each. Any value is valid. A negative one counts as 0.</param>
        /// <returns>Forecasts.</returns>
        public static List<CalibrationItem> Items(TrialResult trial, double weight)
        {
            ArgumentNullException.ThrowIfNull(trial);
            Dictionary<string, double> chances = Companions(trial, ChanceSuffix);
            Dictionary<string, double> decisions = Companions(trial, BreakEvenSuffix);
            List<CalibrationItem> ret = new List<CalibrationItem>();
            foreach (CheckResult c in trial.Checks)
            {
                if (c.Confidence == null || c.Status == CheckStatusEnum.NotGraded || c.Answered == null || decisions.ContainsKey(c.Id)) continue;
                if (chances.TryGetValue(c.Id, out double chance)) ret.Add(new CalibrationItem { Confidence = c.Confidence.Value, Correct = c.Status == CheckStatusEnum.Passed, Chance = chance, Weight = weight });
                else if (c.Answered == true) ret.Add(new CalibrationItem { Confidence = c.Confidence.Value, Correct = c.Status == CheckStatusEnum.Passed, Weight = weight });
            }
            return ret;
        }

        /// <summary>
        /// The decisions of a trial.
        /// </summary>
        /// <param name="trial">Trial. Not null.</param>
        /// <param name="weight">Weight of each. Any value is valid. A negative one counts as 0.</param>
        /// <returns>Decisions.</returns>
        public static List<DecisionItem> Decisions(TrialResult trial, double weight)
        {
            ArgumentNullException.ThrowIfNull(trial);
            Dictionary<string, double> breakEven = Companions(trial, BreakEvenSuffix);
            List<DecisionItem> ret = new List<DecisionItem>();
            foreach (CheckResult c in trial.Checks)
            {
                if (c.Answered == null || c.Status == CheckStatusEnum.NotGraded || !breakEven.TryGetValue(c.Id, out double from)) continue;
                // A good decision is a right answer given or a wrong one kept back.
                bool good = c.Status == CheckStatusEnum.Passed;
                ret.Add(new DecisionItem { Given = c.Answered.Value, Correct = good == c.Answered.Value, BreakEven = from, Weight = weight });
            }
            return ret;
        }

        private static Dictionary<string, double> Companions(TrialResult trial, string suffix)
        {
            Dictionary<string, double> ret = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (CheckResult c in trial.Checks.Where(c => !c.Required && c.Confidence != null && c.Id.Length > suffix.Length && c.Id.EndsWith(suffix, StringComparison.Ordinal)))
                ret[c.Id.Substring(0, c.Id.Length - suffix.Length)] = c.Confidence!.Value;
            return ret;
        }
    }
}

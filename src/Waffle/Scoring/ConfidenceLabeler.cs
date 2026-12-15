namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using Waffle.Reporting;

    /// <summary>
    /// Decides confidence labels. Insufficient: fewer than InsufficientMinCases graded cases, an error rate above
    /// MaxErrorRate, or no graded case. High: at least HighMinCases cases, half-width at most HighMaxHalfWidth, at
    /// least HighMinDeterministicFraction of checks deterministic, error rate under HighMaxErrorRate and judged
    /// checks only from a calibrated judge. Medium: at least MediumMinCases cases, half-width at most
    /// MediumMaxHalfWidth and judged checks only from a calibrated judge (kappa at least MinJudgeKappa). Low:
    /// anything else. Reasons list what keeps the label from the next level. Thread safe (stateless).
    /// </summary>
    public static class ConfidenceLabeler
    {
        /// <summary>
        /// Decide the label.
        /// </summary>
        /// <param name="inputs">Inputs. Not null.</param>
        /// <param name="settings">Thresholds. Not null.</param>
        /// <returns>Label and reasons.</returns>
        public static ConfidenceInfo Label(ConfidenceInputs inputs, ScoringSettings settings)
        {
            ArgumentNullException.ThrowIfNull(inputs);
            ArgumentNullException.ThrowIfNull(settings);
            ConfidenceInfo ret = new ConfidenceInfo();
            double errorRate = inputs.Trials == 0 ? 0 : inputs.ErrorTrials / (double)inputs.Trials;
            if (inputs.Cases == 0)
            {
                ret.Label = ConfidenceLabelEnum.Insufficient;
                ret.Reasons.Add(inputs.NotApplicable > 0 ? "every case not applicable" : "no graded cases");
                return ret;
            }
            if (errorRate > settings.MaxErrorRate + 1e-12)
            {
                ret.Label = ConfidenceLabelEnum.Insufficient;
                ret.Reasons.Add("error rate " + Pct(errorRate) + " above the incomplete threshold " + Pct(settings.MaxErrorRate));
            }
            if (inputs.Cases < settings.InsufficientMinCases)
            {
                ret.Label = ConfidenceLabelEnum.Insufficient;
                ret.Reasons.Add("only " + inputs.Cases + " graded case" + (inputs.Cases == 1 ? "" : "s") + " (at least " + settings.InsufficientMinCases + " needed)");
            }
            if (ret.Reasons.Count > 0) return ret;

            long graded = inputs.DeterministicChecks + inputs.JudgedChecks;
            double detFraction = graded == 0 ? 1.0 : inputs.DeterministicChecks / (double)graded;
            string? judgeProblem = null;
            if (inputs.JudgedChecks > 0)
            {
                if (inputs.JudgeKappa == null) judgeProblem = "judged checks from an uncalibrated judge";
                else if (inputs.JudgeKappa.Value < settings.MinJudgeKappa) judgeProblem = "judge kappa " + N(inputs.JudgeKappa.Value) + " below " + N(settings.MinJudgeKappa);
            }

            List<string> high = new List<string>();
            if (inputs.Cases < settings.HighMinCases) high.Add(inputs.Cases + " cases (High needs " + settings.HighMinCases + ")");
            if (inputs.HalfWidth == null) high.Add("no interval");
            else if (inputs.HalfWidth.Value > settings.HighMaxHalfWidth + 1e-12) high.Add("interval half-width " + Width(inputs.HalfWidth.Value, settings.HighMaxHalfWidth) + " (High needs at most " + N(settings.HighMaxHalfWidth) + ")");
            if (detFraction < settings.HighMinDeterministicFraction - 1e-12) high.Add(Pct(detFraction) + " of checks deterministic (High needs " + Pct(settings.HighMinDeterministicFraction) + ")");
            if (errorRate >= settings.HighMaxErrorRate - 1e-12 && inputs.ErrorTrials > 0) high.Add("error rate " + Pct(errorRate) + " (High needs under " + Pct(settings.HighMaxErrorRate) + ")");
            if (judgeProblem != null) high.Add(judgeProblem);
            if (high.Count == 0)
            {
                ret.Label = ConfidenceLabelEnum.High;
                return ret;
            }

            List<string> medium = new List<string>();
            if (inputs.Cases < settings.MediumMinCases)
                medium.Add((inputs.Cases < settings.IndicativeCases ? "indicative: " : "") + inputs.Cases + " cases (Medium needs " + settings.MediumMinCases + ")");
            if (inputs.HalfWidth == null) medium.Add("no interval");
            else if (inputs.HalfWidth.Value > settings.MediumMaxHalfWidth + 1e-12) medium.Add("interval half-width " + Width(inputs.HalfWidth.Value, settings.MediumMaxHalfWidth) + " (Medium needs at most " + N(settings.MediumMaxHalfWidth) + ")");
            if (judgeProblem != null) medium.Add(judgeProblem);
            if (medium.Count == 0)
            {
                ret.Label = ConfidenceLabelEnum.Medium;
                ret.Reasons.AddRange(high);
                return ret;
            }
            ret.Label = ConfidenceLabelEnum.Low;
            ret.Reasons.AddRange(medium);
            return ret;
        }

        private static string Pct(double v)
        {
            return (v * 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";
        }

        // A half-width just above the limit (0.083 against 0.08) would print as the limit with two decimals.
        private static string Width(double v, double limit)
        {
            string two = N(v);
            return two == N(limit) ? v.ToString("0.000", CultureInfo.InvariantCulture) : two;
        }

        private static string N(double v)
        {
            return v.ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}

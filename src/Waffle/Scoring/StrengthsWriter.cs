namespace Waffle.Scoring
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Reporting;

    /// <summary>
    /// Writes strengths and weaknesses from the counts, with no model involved. A dimension or sub-dimension with
    /// Medium or High confidence and a score at or above StrongThreshold is a strength; at or below WeakThreshold a
    /// weakness. Thread safe (stateless).
    /// </summary>
    public static class StrengthsWriter
    {
        /// <summary>
        /// Write strengths and weaknesses into the output.
        /// </summary>
        /// <param name="output">Scoring output with dimensions filled. Not null.</param>
        /// <param name="cases">Scored cases. Not null.</param>
        /// <param name="settings">Thresholds. Not null.</param>
        public static void Write(ScoringOutput output, IReadOnlyList<CaseResult> cases, ScoringSettings settings)
        {
            ArgumentNullException.ThrowIfNull(output);
            ArgumentNullException.ThrowIfNull(cases);
            ArgumentNullException.ThrowIfNull(settings);
            foreach (DimensionResult d in output.Dimensions)
            {
                List<CaseResult> dc = cases.Where(c => c.Dimension == d.Id && c.Score != null).ToList();
                Consider(output, d.Id, d.Score, d.Confidence, dc, null, settings);
                foreach (SubDimensionResult s in d.SubDimensions)
                    Consider(output, s.Id, s.Score, s.Confidence, dc.Where(c => c.SubDimension == s.Id).ToList(), s.Curve, settings);
            }
        }

        private static void Consider(ScoringOutput output, string id, double? score, ConfidenceInfo conf, List<CaseResult> cases, CurveResult? curve, ScoringSettings settings)
        {
            if (score == null) return;
            if (conf.Label != ConfidenceLabelEnum.High && conf.Label != ConfidenceLabelEnum.Medium) return;
            int passAll = cases.Count(c => c.PassAll);
            if (score.Value >= settings.StrongThreshold - 1e-12)
                output.Strengths.Add("Strong: " + id + ". " + passAll + " of " + cases.Count + " cases fully compliant (" + conf.Label + ").");
            else if (score.Value <= settings.WeakThreshold + 1e-12)
            {
                if (curve != null && curve.Knee != null)
                {
                    CurvePoint? p = curve.Points.FirstOrDefault(x => Math.Abs(x.X - curve.Knee.Value) < 1e-9);
                    string k = N(curve.Knee.Value) + " " + curve.Parameter;
                    output.Weaknesses.Add("Weak: " + id + ". " + k + ": " + (p == null ? 0 : p.FullyCompliant) + " of " + (p == null ? 0 : p.Trials)
                        + " trials fully compliant; compliance falls below " + N(curve.Threshold) + " at " + k + ".");
                }
                else
                {
                    output.Weaknesses.Add("Weak: " + id + ". Score " + score.Value.ToString("0.00", CultureInfo.InvariantCulture) + "; " + passAll + " of " + cases.Count + " cases fully compliant (" + conf.Label + ").");
                }
            }
        }

        private static string N(double v)
        {
            return v.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}

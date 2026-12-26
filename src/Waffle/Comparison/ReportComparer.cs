namespace Waffle.Comparison
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Hashing;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// Paired comparison of two reports. Cases are matched by case id among graded cases (Score not null) in both
    /// reports. For each dimension and sub-dimension the baseline and candidate scores are computed over the
    /// matched cases with the same aggregation as the report (CaseAggregator: kind group means, then sub-dimension
    /// means), and the delta (candidate minus baseline) gets a paired, stratified percentile bootstrap interval
    /// (resampling matched case ids, seeded). Significant: the interval excludes zero. Regression: delta below
    /// minus Tolerance and significant. Improvement: delta above Tolerance and significant. Calibration-scored
    /// dimensions are compared on check pass rates. Uncertain: the delta is beyond the tolerance and not significant. Thread safe (stateless).
    /// </summary>
    public static class ReportComparer
    {
        /// <summary>
        /// Compare two reports.
        /// </summary>
        /// <param name="baseline">Baseline. Not null.</param>
        /// <param name="candidate">Candidate. Not null.</param>
        /// <param name="options">Options, or null for defaults.</param>
        /// <returns>Comparison.</returns>
        /// <exception cref="ArgumentNullException">A report is null.</exception>
        /// <exception cref="WaffleConfigurationException">The graded case sets differ and AllowPartial is false, or nothing matches.</exception>
        public static ComparisonReport Compare(EvaluationReport baseline, EvaluationReport candidate, ComparisonOptions? options)
        {
            ArgumentNullException.ThrowIfNull(baseline);
            ArgumentNullException.ThrowIfNull(candidate);
            ComparisonOptions opt = options ?? new ComparisonOptions();
            foreach (CaseResult c in baseline.Cases) CaseAggregator.ScoreCase(c);
            foreach (CaseResult c in candidate.Cases) CaseAggregator.ScoreCase(c);
            Dictionary<string, CaseResult> b = baseline.Cases.Where(c => c.Score != null).GroupBy(c => c.CaseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            Dictionary<string, CaseResult> c2 = candidate.Cases.Where(c => c.Score != null).GroupBy(c => c.CaseId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

            ComparisonReport ret = new ComparisonReport
            {
                BaselineRunId = baseline.RunId,
                CandidateRunId = candidate.RunId,
                BaselineModel = baseline.Subject.Model,
                CandidateModel = candidate.Subject.Model,
                Options = opt
            };
            ret.UnmatchedCases = b.Keys.Where(k => !c2.ContainsKey(k)).Concat(c2.Keys.Where(k => !b.ContainsKey(k))).OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (ret.UnmatchedCases.Count > 0 && !opt.AllowPartial)
                throw new WaffleConfigurationException(ret.UnmatchedCases.Count + " graded case(s) appear in only one report (first: " + ret.UnmatchedCases[0]
                    + "). Run both with the same selection, variants and seed, or allow a partial comparison.");
            List<string> matched = b.Keys.Where(k => c2.ContainsKey(k)).OrderBy(k => k, StringComparer.Ordinal).ToList();
            if (matched.Count == 0) throw new WaffleConfigurationException("The reports have no graded case in common.");
            if (ret.UnmatchedCases.Count > 0) Warn(ret, ReportMessageCodes.CompareUnmatched, ret.UnmatchedCases.Count + " unmatched case(s) left out of the comparison.", "cases", Text(ret.UnmatchedCases.Count));
            if (baseline.Settings.Seed != candidate.Settings.Seed) Warn(ret, ReportMessageCodes.CompareSeeds, "The reports use different seeds (" + baseline.Settings.Seed + " and " + candidate.Settings.Seed + "), so cases with the same id can have different content.", "baseline", Text(baseline.Settings.Seed), "candidate", Text(candidate.Settings.Seed));
            ret.SettingDifferences = SettingComparer.Compare(baseline, candidate);
            foreach (ReportMessage message in SettingComparer.Warnings(ret.SettingDifferences))
            {
                ret.Warnings.Add(message.Text);
                ret.Messages.Add(message);
            }
            foreach (SuiteInfo s in baseline.Suites)
            {
                SuiteInfo? other = candidate.Suites.FirstOrDefault(x => x.Id == s.Id);
                if (other == null) continue;
                if (other.Version != s.Version) Warn(ret, ReportMessageCodes.CompareSuiteVersion, "Suite " + s.Id + " has version " + s.Version + " in the baseline and " + other.Version + " in the candidate; results should not be pooled.", "suite", s.Id, "baseline", Text(s.Version), "candidate", Text(other.Version));
                else if (!String.Equals(other.Sha256, s.Sha256, StringComparison.Ordinal)) Warn(ret, ReportMessageCodes.CompareSuiteContent, "Suite " + s.Id + " content differs between the reports at the same version.", "suite", s.Id);
            }

            ret.NeededChanges = NeededChanges(opt);
            List<string> dims = matched.Select(k => b[k].Dimension).Distinct(StringComparer.Ordinal).OrderBy(d => DimensionCatalog.IndexOf(d)).ThenBy(d => d, StringComparer.Ordinal).ToList();
            foreach (string dim in dims)
            {
                List<string> ids = matched.Where(k => b[k].Dimension == dim).ToList();
                ret.ChangedCases.AddRange(ids.Where(k => Direction(b[k], c2[k]) != 0).Select(k => new ChangedCase
                {
                    CaseId = k, Dimension = dim, SubDimension = b[k].SubDimension, Kind = b[k].Kind, Baseline = b[k].Score ?? 0, Candidate = c2[k].Score ?? 0
                }));
                ret.Dimensions.Add(Pair(dim, ids, b, c2, opt, CaseAggregator.DimensionScore));
                foreach (string sub in ids.Select(k => b[k].SubDimension).Distinct(StringComparer.Ordinal).OrderBy(s => s, StringComparer.Ordinal))
                    ret.SubDimensions.Add(Pair(sub, ids.Where(k => b[k].SubDimension == sub).ToList(), b, c2, opt, CaseAggregator.SubDimensionScore));
            }
            int few = ret.Dimensions.Count(d => d.TooFewCases);
            if (few > 0)
            {
                int needed = NeededCases(opt);
                Warn(ret, ReportMessageCodes.CompareTooFewCases, Text(few) + " of " + Text(ret.Dimensions.Count) + " dimension(s) have too few cases to tell a change from chance. At least " + Text(needed) + " matched cases are needed.",
                    "few", Text(few), "dimensions", Text(ret.Dimensions.Count), "needed", Text(needed));
            }
            ret.Regression = ret.Dimensions.Any(d => d.Regression);
            ret.Result = ret.Regression ? "REGRESSION" : "PASS";
            return ret;
        }

        private static string Text(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        private static void Warn(ComparisonReport report, string code, string text, params string[] parameters)
        {
            ReportMessage message = new ReportMessage(code, text);
            for (int i = 0; i + 1 < parameters.Length; i += 2) message.Parameters[parameters[i]] = parameters[i + 1];
            report.Warnings.Add(text);
            report.Messages.Add(message);
        }

        /// <summary>
        /// Two-sided exact binomial sign test: the probability, with p = 0.5, of a split at least as uneven as up
        /// against down.
        /// </summary>
        /// <param name="up">Cases that improved. Below zero counts as zero.</param>
        /// <param name="down">Cases that got worse. Below zero counts as zero.</param>
        /// <returns>P-value in 0..1.</returns>
        public static double SignTest(int up, int down)
        {
            up = Math.Clamp(up, 0, Int32.MaxValue / 2);
            down = Math.Clamp(down, 0, Int32.MaxValue / 2);
            int n = up + down;
            if (n <= 0) return 1.0;
            int k = Math.Min(up, down);
            double tail = 0;
            double logHalfN = n * Math.Log(0.5);
            for (int i = 0; i <= k; i++) tail += Math.Exp(LogChoose(n, i) + logHalfN);
            return Math.Min(1.0, 2 * tail);
        }

        /// <summary>
        /// The fewest cases that have to change, all in one direction, for the sign test to give a value below the limit. 0 when the
        /// limit is 0, because then no number of cases is enough.
        /// </summary>
        private static int NeededChanges(ComparisonOptions opt)
        {
            if (opt.Alpha <= 0) return 0;
            int cases = 1;
            while (SignTest(cases, 0) >= opt.Alpha) cases++;
            return cases;
        }

        /// <summary>
        /// The fewest matched cases with which a change can be significant, or 0 when no number is enough.
        /// </summary>
        private static int NeededCases(ComparisonOptions opt)
        {
            int changes = NeededChanges(opt);
            return changes < 1 ? 0 : Math.Max(changes, opt.MinMatchedCases);
        }

        /// <summary>
        /// 1 when the candidate scored higher, -1 when it scored lower, 0 when the scores are equal.
        /// </summary>
        private static int Direction(CaseResult baseline, CaseResult candidate)
        {
            double delta = (candidate.Score ?? 0) - (baseline.Score ?? 0);
            return delta > 1e-12 ? 1 : delta < -1e-12 ? -1 : 0;
        }

        private static double LogChoose(int n, int k)
        {
            double r = 0;
            for (int i = 1; i <= k; i++) r += Math.Log(n - k + i) - Math.Log(i);
            return r;
        }

        private static DimensionComparison Pair(string id, List<string> ids, Dictionary<string, CaseResult> b, Dictionary<string, CaseResult> c, ComparisonOptions opt, Func<IEnumerable<CaseResult>, double?> score)
        {
            DimensionComparison r = new DimensionComparison { Id = id, MatchedCases = ids.Count };
            r.Baseline = score(ids.Select(k => b[k]));
            r.Candidate = score(ids.Select(k => c[k]));
            if (r.Baseline == null || r.Candidate == null) return r;
            r.Delta = r.Candidate.Value - r.Baseline.Value;
            r.TooFewCases = ids.Count < NeededCases(opt);
            ScoreInterval iv = BootstrapInterval.Compute(ids, k => b[k].SubDimension + "|" + b[k].Kind,
                sample =>
                {
                    double? x = score(sample.Select(k => b[k]));
                    double? y = score(sample.Select(k => c[k]));
                    return x == null || y == null ? (double?)null : y.Value - x.Value;
                }, opt.BootstrapResamples, SeededRandom.From(opt.Seed, "compare", id));
            r.Low = iv.Low;
            r.High = iv.High;
            int up = ids.Count(k => Direction(b[k], c[k]) > 0);
            int down = ids.Count(k => Direction(b[k], c[k]) < 0);
            r.Discordant = up + down;
            r.SignTestP = r.Discordant == 0 ? (double?)null : SignTest(up, down);
            bool intervalExcludesZero = iv.Low != null && iv.High != null && (iv.Low.Value > 1e-12 || iv.High.Value < -1e-12);
            // A bootstrap over a handful of cases is overconfident (one case gives a point interval), so a change is
            // significant only when the interval excludes zero, enough cases matched, and the paired sign test agrees.
            r.Significant = intervalExcludesZero && ids.Count >= Math.Max(1, opt.MinMatchedCases) && r.SignTestP != null && r.SignTestP.Value < opt.Alpha;
            r.Regression = r.Significant && r.Delta.Value < -opt.Tolerance;
            r.Improvement = r.Significant && r.Delta.Value > opt.Tolerance;
            r.Uncertain = !r.Significant && Math.Abs(r.Delta.Value) > opt.Tolerance;
            return r;
        }
    }
}

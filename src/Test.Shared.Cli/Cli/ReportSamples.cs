namespace Test.Shared.Cli
{
    using System;
    using System.Collections.Generic;
    using Waffle.Graders;
    using Waffle.Reporting;

    /// <summary>
    /// Hand-built reports for CLI tests.
    /// </summary>
    public static class ReportSamples
    {
        /// <summary>
        /// A report with one dimension, one sub-dimension and graded cases with the given scores.
        /// </summary>
        /// <param name="model">Model name.</param>
        /// <param name="caseScores">Case scores; the dimension score is their mean.</param>
        /// <returns>Report.</returns>
        public static EvaluationReport Make(string model, List<double> caseScores)
        {
            EvaluationReport r = new EvaluationReport();
            r.RunId = "wfr_test" + model;
            r.StartedUtc = new DateTime(2026, 12, 14, 17, 2, 11, DateTimeKind.Utc);
            r.Subject.Model = model;
            r.Settings.Seed = 1;
            double sum = 0;
            for (int i = 0; i < caseScores.Count; i++)
            {
                sum += caseScores[i];
                CaseResult c = new CaseResult
                {
                    CaseId = "output.json.bare/v" + i,
                    Template = "output.json.bare",
                    Dimension = "output",
                    SubDimension = "output.json",
                    Score = caseScores[i],
                    PassAll = caseScores[i] >= 1,
                    PassAny = caseScores[i] >= 1
                };
                TrialResult t = new TrialResult { Trial = 1, Status = TrialStatusEnum.Graded, Score = caseScores[i] };
                int passed = (int)Math.Round(caseScores[i] * 10);
                for (int k = 0; k < 10; k++)
                    t.Checks.Add(new CheckResult { Id = "check" + k, Status = k < passed ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, Required = true, GradedBy = "constraints" });
                c.Trials.Add(t);
                r.Cases.Add(c);
            }
            double mean = caseScores.Count > 0 ? sum / caseScores.Count : 0;
            DimensionResult d = new DimensionResult { Id = "output", Name = "Output formatting", Score = mean, Low = mean, High = mean, Cases = caseScores.Count, Trials = caseScores.Count };
            d.SubDimensions.Add(new SubDimensionResult { Id = "output.json", Score = mean, Low = mean, High = mean, Cases = caseScores.Count });
            r.Dimensions.Add(d);
            r.Overall = new OverallResult { Score = mean, Low = mean, High = mean, Dimensions = 1 };
            return r;
        }
    }
}

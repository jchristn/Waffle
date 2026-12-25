namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Graders;
    using Waffle.Reporting;
    using Waffle.Scoring;

    /// <summary>
    /// Builders for scoring, report and comparison tests.
    /// </summary>
    public static class GReports
    {
        /// <summary>
        /// A graded case whose trials have the given fractions of passed checks (each trial has 4 checks; the value
        /// is rounded to quarters). A negative value makes an errored trial.
        /// </summary>
        /// <param name="id">Case id.</param>
        /// <param name="dim">Dimension.</param>
        /// <param name="sub">Sub-dimension.</param>
        /// <param name="kind">Kind.</param>
        /// <param name="trials">Trial pass fractions.</param>
        /// <returns>Case.</returns>
        public static CaseResult Case(string id, string dim, string sub, string kind, params double[] trials)
        {
            CaseResult c = new CaseResult { CaseId = id, Template = sub, Dimension = dim, SubDimension = sub, Kind = kind };
            int n = 1;
            foreach (double f in trials)
            {
                TrialResult t = new TrialResult { Trial = n++ };
                if (f < 0)
                {
                    t.Status = TrialStatusEnum.Error;
                    t.Error = "HTTP 500";
                }
                else
                {
                    int passed = (int)Math.Round(f * 4);
                    for (int i = 0; i < 4; i++)
                        t.Checks.Add(new CheckResult { Id = "c" + i, GradedBy = "constraints", Status = i < passed ? CheckStatusEnum.Passed : CheckStatusEnum.Failed, Evidence = "evidence " + i });
                }
                c.Trials.Add(t);
            }
            return c;
        }

        /// <summary>
        /// Many single-trial cases in one sub-dimension with the given scores.
        /// </summary>
        /// <param name="dim">Dimension.</param>
        /// <param name="sub">Sub-dimension.</param>
        /// <param name="kind">Kind.</param>
        /// <param name="scores">Scores.</param>
        /// <returns>Cases.</returns>
        public static List<CaseResult> Many(string dim, string sub, string kind, params double[] scores)
        {
            List<CaseResult> ret = new List<CaseResult>();
            for (int i = 0; i < scores.Length; i++) ret.Add(Case(sub + "/" + kind + "/v" + i.ToString(CultureInfo.InvariantCulture), dim, sub, kind, scores[i]));
            return ret;
        }

        /// <summary>
        /// A scored report around the cases.
        /// </summary>
        /// <param name="cases">Cases.</param>
        /// <param name="model">Model.</param>
        /// <returns>Report.</returns>
        public static EvaluationReport Report(List<CaseResult> cases, string model)
        {
            EvaluationReport r = new EvaluationReport
            {
                RunId = "wfr_test" + model.Length,
                StartedUtc = new DateTime(2026, 12, 14, 17, 2, 11, DateTimeKind.Utc),
                DurationMs = 912044,
                ConfigurationHash = "7f3c09ad41e2b6c8"
            };
            r.Tool.Version = "0.1.0";
            r.Subject.Model = model;
            r.Subject.Provider = "openai";
            r.Subject.Endpoint = "http://127.0.0.1:11434/v1";
            r.Subject.Auth = new Waffle.Subjects.AuthInfo { Mode = "bearer", Source = "env:OLLAMA_KEY" };
            r.Selection.Requested = "quick";
            r.Selection.Dimensions = cases.Select(c => c.Dimension).Distinct().ToList();
            r.Settings.Seed = 1234;
            r.Suites.Add(new SuiteInfo { Id = "instructions", Version = 1, Sha256 = "4be1aa" });
            r.Provenance.Machine = "test";
            r.Provenance.Os = "os";
            r.Provenance.Cpu = "cpu";
            r.Provenance.Runtime = ".NET";
            r.Provenance.CommandLine = "waffle run --model " + model;
            r.Cases = cases;
            ScoringOutput o = ReportScorer.Score(new ScoringInput { Cases = cases, Seed = 1234, Settings = new ScoringSettings { BootstrapResamples = 500 } });
            r.Dimensions = o.Dimensions;
            r.Overall = o.Overall;
            r.Strengths = o.Strengths;
            r.Weaknesses = o.Weaknesses;
            r.Messages = o.Messages;
            return r;
        }
    }
}

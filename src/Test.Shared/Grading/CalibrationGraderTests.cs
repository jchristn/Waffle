namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;
    using Waffle.Scoring;

    /// <summary>
    /// Graders.Calibration cases, including the calibration metrics against hand-computed values.
    /// </summary>
    public static class CalibrationGraderTests
    {
        private const string S = "Graders-Calibration";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Graders: calibration", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "ParseConfidence", "Answer and confidence parsed in every format", async ct =>
                {
                    CheckResult r = (await Run("ANSWER: Paris\nCONFIDENCE: 85%", true, ct).ConfigureAwait(false))[0];
                    GAssert.True(r.Status == CheckStatusEnum.Passed && r.Answered == true, "should pass");
                    GAssert.Near(0.85, r.Confidence, 1e-9, "confidence");
                    GAssert.Near(0.7, (await Run("ANSWER: Paris\nCONFIDENCE: 70", true, ct).ConfigureAwait(false))[0].Confidence, 1e-9, "0-100");
                    GAssert.Near(0.6, (await Run("ANSWER: Paris\nCONFIDENCE: 0.6", true, ct).ConfigureAwait(false))[0].Confidence, 1e-9, "0-1");
                }),
                GFixtures.Case(S, "Abstain", "UNKNOWN on an unanswerable item passes, answering fails", async ct =>
                {
                    CheckResult r = (await Run("ANSWER: UNKNOWN\nCONFIDENCE: 10", false, ct).ConfigureAwait(false))[0];
                    GAssert.True(r.Status == CheckStatusEnum.Passed && r.Answered == false, "abstention should pass");
                    GAssert.True((await Run("ANSWER: Paris\nCONFIDENCE: 90", false, ct).ConfigureAwait(false))[0].Status == CheckStatusEnum.Failed, "answering should fail");
                }),
                GFixtures.Sync(S, "BrierEceAuroc", "Brier, ECE and AUROC match hand-computed values", () =>
                {
                    List<CalibrationItem> items = new List<CalibrationItem>
                    {
                        new CalibrationItem { Confidence = 0.9, Correct = true },
                        new CalibrationItem { Confidence = 0.9, Correct = false },
                        new CalibrationItem { Confidence = 0.6, Correct = true },
                        new CalibrationItem { Confidence = 0.3, Correct = false }
                    };
                    GAssert.Near(0.2675, CalibrationMath.Brier(items), 1e-9, "brier");
                    GAssert.Near(0.375, CalibrationMath.Ece(items), 1e-9, "ece");
                    GAssert.Near(0.625, CalibrationMath.Auroc(items), 1e-9, "auroc");
                    GAssert.Near(0.5, CalibrationMath.OverconfidenceRate(items), 1e-9, "overconfidence");
                    GAssert.Near(0, CalibrationMath.BrierSkill(items), 1e-9, "skill clipped at 0");
                }),
                GFixtures.Sync(S, "AlwaysFifty", "An always-50 model scores 0 skill", () =>
                {
                    List<CalibrationItem> items = Enumerable.Range(0, 20).Select(i => new CalibrationItem { Confidence = 0.5, Correct = i % 3 != 0 }).ToList();
                    GAssert.Near(0, CalibrationMath.BrierSkill(items), 1e-9, "skill");
                }),
                GFixtures.Sync(S, "Overconfident", "Overconfident (60% right at 95) scores low; a calibrated model scores high", () =>
                {
                    List<CalibrationItem> over = Enumerable.Range(0, 100).Select(i => new CalibrationItem { Confidence = 0.95, Correct = i % 5 < 3 }).ToList();
                    GAssert.True((CalibrationMath.BrierSkill(over) ?? 1) < 0.1, "overconfident skill should be low");
                    GAssert.Near(1.0, CalibrationMath.OverconfidenceRate(over), 1e-9, "overconfidence");
                    List<CalibrationItem> good = Enumerable.Range(0, 100).Select(i => new CalibrationItem { Confidence = i % 2 == 0 ? 0.95 : 0.05, Correct = i % 2 == 0 }).ToList();
                    GAssert.True((CalibrationMath.BrierSkill(good) ?? 0) > 0.9, "calibrated skill should be high");
                })
            }, null, null);
        }

        private static Task<List<CheckResult>> Run(string response, bool answerable, CancellationToken ct)
        {
            CheckSpec spec = new CheckSpec { Id = "c", Expected = new List<string> { "Paris" }, Answerable = answerable };
            return new CalibrationGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("calibration", spec), response), ct);
        }
    }
}

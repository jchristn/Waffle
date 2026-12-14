namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Exceptions;
    using Waffle.Judging;

    /// <summary>
    /// Judge cases.
    /// </summary>
    public static class JudgeTests
    {
        private const string S = "Judge";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Judge", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "TemperatureZero", "The judge sends temperature 0 and parses the verdict", async ct =>
                {
                    FakeSubject subject = new FakeSubject("gpt-6.1", "VERDICT: FAIL\nEVIDENCE: \"invented a number\"");
                    using (SubjectJudge judge = new SubjectJudge(subject, new JudgeOptions { SubjectModel = "claude-sonnet-5-5" }))
                    {
                        JudgeVerdict v = await judge.EvaluateAsync(new JudgeRequest { Criterion = "faithful", Response = "x" }, ct).ConfigureAwait(false);
                        GAssert.True(!v.Passed, "verdict should be FAIL");
                        GAssert.Near(0, subject.Requests[0].Sampling.Temperature, 1e-12, "temperature");
                        GAssert.Equal(1L, judge.Requests, "requests");
                        GAssert.Equal("openai", judge.Info.Family, "family");
                        GAssert.True(!judge.Info.Warnings.Exists(w => w.Contains("same model family")), "no same-family warning");
                    }
                    GAssert.True(subject.Disposed, "subject disposed with judge");
                }),
                GFixtures.Sync(S, "SameFamilyWarning", "A judge from the subject's family produces a warning", () =>
                {
                    using (SubjectJudge judge = new SubjectJudge(new FakeSubject("claude-opus-5-5"), new JudgeOptions { SubjectModel = "claude-sonnet-5-5" }))
                    {
                        GAssert.True(judge.Info.Warnings.Exists(w => w.Contains("same model family")), "expected same-family warning");
                    }
                }),
                GFixtures.Case(S, "RetriesThenFails", "Transient errors and unparseable replies are retried, then a JudgeException", async ct =>
                {
                    FakeSubject subject = new FakeSubject("judge", "!transient", "no verdict here", "VERDICT: PASS\nEVIDENCE: ok");
                    using (SubjectJudge judge = new SubjectJudge(subject, new JudgeOptions { MaxRetries = 3 }) { RetryBaseDelayMs = 0 })
                    {
                        GAssert.True((await judge.EvaluateAsync(new JudgeRequest { Criterion = "c", Response = "r" }, ct).ConfigureAwait(false)).Passed, "third attempt passes");
                    }
                    FakeSubject bad = new FakeSubject("judge", "junk", "junk");
                    using (SubjectJudge judge = new SubjectJudge(bad, new JudgeOptions { MaxRetries = 1 }) { RetryBaseDelayMs = 0 })
                    {
                        try
                        {
                            await judge.EvaluateAsync(new JudgeRequest { Criterion = "c", Response = "r" }, ct).ConfigureAwait(false);
                            throw new InvalidOperationException("Expected JudgeException.");
                        }
                        catch (JudgeException) { }
                    }
                }),
                GFixtures.Sync(S, "Kappa", "Cohen's kappa against hand-computed values", () =>
                {
                    List<bool> a = new List<bool> { true, true, true, true, true, true, true, false, false, false };
                    List<bool> b = new List<bool> { true, true, true, true, true, false, false, false, false, true };
                    GAssert.Near(0.3478261, CohenKappa.Compute(a, b), 1e-6, "kappa");
                    GAssert.Near(1.0, CohenKappa.Compute(a, a), 1e-12, "perfect");
                    GAssert.True(CohenKappa.Compute(new List<bool> { true, true }, new List<bool> { true, true }) == null, "undefined kappa is null");
                }),
                GFixtures.Case(S, "Calibrate", "Calibration grades human labels and reports kappa", async ct =>
                {
                    CalibrationLabelFile file = CalibrationLabelReader.Parse("{ // human labels\n \"labels\": [ {\"id\":\"1\",\"criterion\":\"c\",\"response\":\"good\",\"humanVerdict\":true}, {\"id\":\"2\",\"criterion\":\"c\",\"response\":\"bad\",\"humanVerdict\":false}, {\"id\":\"3\",\"criterion\":\"c\",\"response\":\"good too\",\"humanVerdict\":false}, ] }", "inline");
                    JudgeCalibrationResult r = await JudgeCalibrator.CalibrateAsync(new FakeJudge(), file, 0.6, ct).ConfigureAwait(false);
                    GAssert.Equal(3, r.Labels, "labels");
                    GAssert.Equal(2, r.Agreements, "agreements");
                    GAssert.Equal("3", r.Disagreements[0], "disagreement");
                    GAssert.Near(0.4, r.Kappa, 1e-9, "kappa");
                    GAssert.True(!r.Calibrated, "not calibrated");
                }),
                GFixtures.Sync(S, "Families", "Model family detection", () =>
                {
                    GAssert.Equal("anthropic", ModelFamily.Detect("us.anthropic.claude-sonnet-5-5"), "bedrock id");
                    GAssert.Equal("openai", ModelFamily.Detect("o3-mini"), "o-series");
                    GAssert.Equal("qwen", ModelFamily.Detect("qwen3.8:27b"), "qwen");
                    GAssert.Equal("google", ModelFamily.Detect("gemini-3-pro"), "gemini");
                    GAssert.True(ModelFamily.Detect("mystery-model") == null, "unknown");
                })
            }, null, null);
        }
    }
}

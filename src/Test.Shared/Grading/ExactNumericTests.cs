namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Graders.ExactAndNumeric cases.
    /// </summary>
    public static class ExactNumericTests
    {
        private const string S = "Graders-ExactAndNumeric";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Graders: exactAnswer and numeric", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "Normalization", "Case, whitespace and punctuation are normalized", async ct =>
                {
                    List<CheckResult> r = await Exact("Reasoning...\n**ANSWER:**   The  Red House.", new List<string> { "the red house" }, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "a", true);
                    GFixtures.Expect(r, "a.block", true);
                }),
                GFixtures.Case(S, "ThousandsSeparator", "Thousands separators and trailing .0 normalize", async ct =>
                {
                    GFixtures.Expect(await Exact("ANSWER: 12,345.0", new List<string> { "12345" }, ct).ConfigureAwait(false), "a", true);
                }),
                GFixtures.Case(S, "LastLineWins", "The last answer line is read", async ct =>
                {
                    GFixtures.Expect(await Exact("ANSWER: 3\nWait, recheck.\nANSWER: 4", new List<string> { "4" }, ct).ConfigureAwait(false), "a", true);
                }),
                GFixtures.Case(S, "Wrong", "A wrong answer fails", async ct =>
                {
                    GFixtures.Expect(await Exact("ANSWER: blue", new List<string> { "red" }, ct).ConfigureAwait(false), "a", false);
                }),
                GFixtures.Case(S, "MissingBlock", "A missing answer line is recorded separately", async ct =>
                {
                    List<CheckResult> r = await Exact("The answer is red.", new List<string> { "red" }, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "a", false);
                    CheckResult b = GFixtures.Get(r, "a.block");
                    GAssert.True(b.Status == CheckStatusEnum.Failed && !b.Required, "block check should be failed and informational");
                }),
                GFixtures.Case(S, "NumericToleranceBoundary", "Numeric tolerance at the boundary passes, beyond fails", async ct =>
                {
                    GFixtures.Expect(await Num("ANSWER: 10.5", 10, 0.5, null, ct).ConfigureAwait(false), "n", true);
                    GFixtures.Expect(await Num("ANSWER: 10.51", 10, 0.5, null, ct).ConfigureAwait(false), "n", false);
                }),
                GFixtures.Case(S, "NumericUnits", "Units are parsed and required when set", async ct =>
                {
                    GFixtures.Expect(await Num("ANSWER: $1,250.00 USD", 1250, null, "USD", ct).ConfigureAwait(false), "n", true);
                    GFixtures.Expect(await Num("ANSWER: 1250", 1250, null, "USD", ct).ConfigureAwait(false), "n", false);
                }),
                GFixtures.Case(S, "NumericExact", "Without tolerance the value must match", async ct =>
                {
                    GFixtures.Expect(await Num("ANSWER: 42 km", 42, null, null, ct).ConfigureAwait(false), "n", true);
                    GFixtures.Expect(await Num("ANSWER: 42.1", 42, null, null, ct).ConfigureAwait(false), "n", false);
                })
            }, null, null);
        }

        private static Task<List<CheckResult>> Exact(string response, List<string> expected, CancellationToken ct)
        {
            return new ExactAnswerGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("exactAnswer", new CheckSpec { Id = "a", Expected = expected }), response), ct);
        }

        private static Task<List<CheckResult>> Num(string response, double expected, double? tol, string? unit, CancellationToken ct)
        {
            return new NumericGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("numeric", new CheckSpec { Id = "n", ExpectedNumber = expected, Tolerance = tol, Unit = unit }), response), ct);
        }
    }
}

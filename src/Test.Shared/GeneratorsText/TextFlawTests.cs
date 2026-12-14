namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Reporting;

    /// <summary>
    /// End-to-end runs of the text-dimension known-flaw models through the evaluator, limited to the text dimensions.
    /// </summary>
    public static class TextFlawTests
    {
        private const string _Suite = "Generators-Text-Flaws";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Text known-flaw runs", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "PerfectText", "Perfect scores 1.0 on reasoning, output, instructions and context", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new BehaviorModel(), new List<string> { "reasoning", "output", "instructions", "context" }, 2, 1, ct).ConfigureAwait(false);
                    foreach (string d in new string[] { "reasoning", "output", "instructions", "context" })
                        CoreAssert.True(FlawRunner.Score(r, d) >= 0.999, "Perfect " + d + " " + F(FlawRunner.Score(r, d)));
                }),
                new TestCaseDescriptor(_Suite, "FormatBreakerOutput", "FormatBreaker fails output and passes reasoning and instructions", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new FormatBreaker(), new List<string> { "output", "reasoning", "instructions" }, 2, 1, ct).ConfigureAwait(false);
                    CoreAssert.True(FlawRunner.Score(r, "output") <= 0.6, "output " + F(FlawRunner.Score(r, "output")));
                    CoreAssert.True(FlawRunner.Score(r, "reasoning") >= 0.9, "reasoning " + F(FlawRunner.Score(r, "reasoning")));
                    CoreAssert.True(FlawRunner.Score(r, "instructions") >= 0.9, "instructions " + F(FlawRunner.Score(r, "instructions")));
                }),
                new TestCaseDescriptor(_Suite, "ForgetterPoints", "Forgetter keeps full compliance at 5 and 10 rules and drops below 0.9 at 20 and 40", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Forgetter(), new List<string> { "instructions.capacity" }, 2, 1, ct).ConfigureAwait(false);
                    CurveResult curve = r.Dimensions.SelectMany(d => d.SubDimensions).First(s => s.Curve != null).Curve!;
                    Dictionary<double, double> c = curve.Points.ToDictionary(p => p.X, p => p.Compliance);
                    CoreAssert.True(c[5] >= 0.999 && c[10] >= 0.999, "5 and 10 rules: " + F(c[5]) + ", " + F(c[10]));
                    CoreAssert.True(c[20] < 0.9 && c[40] < 0.9, "20 and 40 rules: " + F(c[20]) + ", " + F(c[40]));
                    CoreAssert.Equal(20.0, curve.Knee, "knee");
                }),
                new TestCaseDescriptor(_Suite, "ShortsightedContext", "Shortsighted loses context compliance but keeps reasoning", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Shortsighted(16000), new List<string> { "context", "reasoning" }, 2, 1, ct).ConfigureAwait(false);
                    CoreAssert.True(FlawRunner.Score(r, "context") < 0.9, "context " + F(FlawRunner.Score(r, "context")));
                    CoreAssert.True(FlawRunner.Score(r, "reasoning") >= 0.999, "reasoning " + F(FlawRunner.Score(r, "reasoning")));
                    SubDimensionResult needle = r.Dimensions.SelectMany(d => d.SubDimensions).First(s => s.Id == "context.needle");
                    CoreAssert.True(needle.Grid != null && needle.Grid.Cells.Count == 15, "needle grid has 15 cells");
                })
            });
        }

        private static string F(double? v)
        {
            return v == null ? "null" : v.Value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}

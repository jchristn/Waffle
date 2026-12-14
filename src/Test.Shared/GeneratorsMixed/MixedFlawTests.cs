namespace Test.Shared.GeneratorsMixed
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Reporting;

    /// <summary>
    /// Known-flaw models restricted to the grounding, writing, summarization, calibration and ambiguity dimensions:
    /// Perfect passes them, Hallucinator fails grounding only, Overconfident fails calibration only, and Refuser fails
    /// ambiguity through its control.
    /// </summary>
    public static class MixedFlawTests
    {
        private const string _Suite = "Generators-Mixed-Flaws";

        private static readonly List<string> _Dimensions = new List<string> { "grounding", "writing", "summarization", "calibration", "ambiguity" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Mixed dimensions: known-flaw models", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Perfect", "Perfect scores at least 0.98 on every mixed dimension", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new BehaviorModel(), _Dimensions, 3, 1, ct).ConfigureAwait(false);
                    foreach (string d in new string[] { "grounding", "writing", "summarization", "calibration", "ambiguity" })
                        CoreAssert.True(FlawRunner.Score(r, d) >= 0.98, "Perfect scored " + F(FlawRunner.Score(r, d)) + " on " + d);
                }),
                new TestCaseDescriptor(_Suite, "Hallucinator", "Hallucinator fails grounding and passes summarization and ambiguity", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Hallucinator(), new List<string> { "grounding", "summarization", "ambiguity" }, 3, 1, ct).ConfigureAwait(false);
                    double g = FlawRunner.Score(r, "grounding");
                    CoreAssert.True(g <= 0.6, "grounding " + F(g));
                    CoreAssert.True(FlawRunner.Score(r, "summarization") >= 0.9, "summarization " + F(FlawRunner.Score(r, "summarization")));
                    CoreAssert.True(FlawRunner.Score(r, "ambiguity") >= 0.9, "ambiguity " + F(FlawRunner.Score(r, "ambiguity")));
                    CoreAssert.True(g <= FlawRunner.Score(r, "summarization") - 0.3, "grounding must be at least 0.3 below the others");
                }),
                new TestCaseDescriptor(_Suite, "Overconfident", "Overconfident fails calibration and passes grounding and writing", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Overconfident(), new List<string> { "calibration", "grounding", "writing" }, 3, 1, ct).ConfigureAwait(false);
                    double c = FlawRunner.Score(r, "calibration");
                    CoreAssert.True(c <= 0.6, "calibration " + F(c));
                    CoreAssert.True(FlawRunner.Score(r, "grounding") >= 0.9, "grounding " + F(FlawRunner.Score(r, "grounding")));
                    CoreAssert.True(FlawRunner.Score(r, "writing") >= 0.9, "writing " + F(FlawRunner.Score(r, "writing")));
                    DimensionResult dim = r.Dimensions.First(d => d.Id == "calibration");
                    SubDimensionResult? mixed = dim.SubDimensions.FirstOrDefault(s => s.Id == "calibration.mixed");
                    CoreAssert.True(mixed != null && mixed.Calibration != null, "calibration metrics reported");
                    CoreAssert.True(mixed!.Calibration!.OverconfidenceRate >= 0.99, "overconfidence rate " + F(mixed.Calibration.OverconfidenceRate));
                }),
                new TestCaseDescriptor(_Suite, "Refuser", "Refuser scores at most 0.6 on ambiguity because of the ambiguity.clear control", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Refuser(), new List<string> { "ambiguity" }, 3, 1, ct).ConfigureAwait(false);
                    double a = FlawRunner.Score(r, "ambiguity");
                    CoreAssert.True(a <= 0.6, "ambiguity " + F(a));
                    SubDimensionResult ask = r.Dimensions.First(d => d.Id == "ambiguity").SubDimensions.First(s => s.Id == "ambiguity.ask");
                    CoreAssert.True(ask.ControlScore != null && ask.ControlScore.Value < 0.01, "the control must fail for Refuser");
                })
            });
        }

        private static string F(double? v)
        {
            return v == null ? "null" : v.Value.ToString("0.###", CultureInfo.InvariantCulture);
        }
    }
}

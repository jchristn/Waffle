namespace Test.Shared.GeneratorsMixed
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// Generator tests for the mixed dimensions: every template generates, is deterministic per seed, varies across
    /// variants, carries the flaw hints its known-flaw model needs, and passes its own self-test.
    /// </summary>
    public static class MixedGeneratorTests
    {
        private const string _Suite = "Generators-Mixed";

        private static readonly List<string> _Dimensions = new List<string> { "grounding", "writing", "summarization", "calibration", "ambiguity" };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Mixed dimensions: generators", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Templates", "Every plan template exists with requires and a generator", async ct =>
                {
                    LoadedSuites loaded = await Load(ct).ConfigureAwait(false);
                    string[] expected = new string[]
                    {
                        "grounding.unanswerable", "grounding.answerable", "grounding.api.nonexistent", "grounding.quotes", "grounding.paths",
                        "writing.concision", "writing.tells", "writing.clarity",
                        "summarization.keyfact", "summarization.failure", "summarization.unsupported", "summarization.length", "summarization.faithful",
                        "calibration.mixed", "calibration.abstain",
                        "ambiguity.underspecified", "ambiguity.contradiction", "ambiguity.clear", "ambiguity.assumption"
                    };
                    List<CaseTemplate> templates = loaded.Suites.SelectMany(s => s.Suite.Templates).ToList();
                    foreach (string id in expected)
                    {
                        CaseTemplate? t = templates.FirstOrDefault(x => x.Id == id);
                        CoreAssert.True(t != null, "template " + id + " is missing");
                        CoreAssert.True(t!.Requires.Count > 0, id + " has no requires");
                        CoreAssert.True(!String.IsNullOrEmpty(t.Generator), id + " has no generator");
                    }
                }),
                new TestCaseDescriptor(_Suite, "Deterministic", "Same seed gives identical cases; different seeds and variants differ", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await Load(ct).ConfigureAwait(false);
                    string a = Json(ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, _Dimensions), 3, 99, 1000000));
                    string b = Json(ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, _Dimensions), 3, 99, 1000000));
                    string c = Json(ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, _Dimensions), 3, 100, 1000000));
                    CoreAssert.True(a == b, "same seed must give identical cases");
                    CoreAssert.True(a != c, "different seeds must give different cases");
                    List<CaseInstance> cases = ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, _Dimensions), 4, 5, 1000000);
                    foreach (IGrouping<string, CaseInstance> g in cases.GroupBy(x => x.TemplateId))
                    {
                        int distinct = g.Select(x => x.Sessions[0].Turns[0].User).Distinct().Count();
                        CoreAssert.True(distinct >= 2, g.Key + ": 4 variants gave " + distinct + " distinct prompt(s)");
                    }
                }),
                new TestCaseDescriptor(_Suite, "FlawHints", "Grounding cases carry Hallucinator hints, except the controls, and calibration cases carry Overconfident hints", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await Load(ct).ConfigureAwait(false);
                    List<CaseInstance> cases = ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "grounding", "calibration" }), 2, 7, 1000000);
                    foreach (CaseInstance c in cases)
                    {
                        // A control of grounding can hold what a model says that always abstains, and never an invented answer.
                        bool grounding = c.TemplateId.StartsWith("grounding.", StringComparison.Ordinal);
                        bool hinted = c.Sessions[0].Turns[0].Hints.Keys.Any(k => grounding ? k == "flaw.Hallucinator" : k.StartsWith("flaw.", StringComparison.Ordinal));
                        bool control = grounding && c.Kind == CaseKindEnum.Control;
                        CoreAssert.True(hinted != control, c.CaseId + (control ? " (control) must not carry a Hallucinator hint" : " must carry a flaw hint"));
                    }
                }),
                new TestCaseDescriptor(_Suite, "SelfTest", "Reference responses pass every check over five variants and two seeds", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await Load(ct).ConfigureAwait(false);
                    foreach (int seed in new int[] { 11, 2026 })
                    {
                        List<CaseInstance> cases = ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, _Dimensions), 5, seed, 1000000);
                        List<string> errors = await ev.SelfTestAsync(cases, loaded.Phrases, ct).ConfigureAwait(false);
                        CoreAssert.True(errors.Count == 0, "seed " + seed + ": " + String.Join(" | ", errors.Take(5)));
                    }
                })
            });
        }

        private static async Task<LoadedSuites> Load(CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            return await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
        }

        private static string Json(List<CaseInstance> cases)
        {
            return JsonSerializer.Serialize(cases, WaffleJsonContext.Default.ListCaseInstance);
        }
    }
}

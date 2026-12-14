namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Serialization;
    using Waffle.Suites;

    /// <summary>
    /// Determinism of case generation across every built-in template.
    /// </summary>
    public static class GeneratorDeterminismTests
    {
        private const string _Suite = "Generators-Determinism";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Generator determinism", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "SameSeedIdentical", "Same seed gives identical cases for every built-in template", async ct =>
                {
                    string a = await Generate(1234, ct).ConfigureAwait(false);
                    string b = await Generate(1234, ct).ConfigureAwait(false);
                    CoreAssert.True(a == b, "cases differ between two generations with the same seed");
                }),
                new TestCaseDescriptor(_Suite, "DifferentSeedsDiffer", "Different seeds give different cases", async ct =>
                {
                    string a = await Generate(1234, ct).ConfigureAwait(false);
                    string b = await Generate(4321, ct).ConfigureAwait(false);
                    CoreAssert.True(a != b, "cases are identical for different seeds");
                }),
                new TestCaseDescriptor(_Suite, "CaseIdsUnique", "Generated case ids are unique and carry their template id", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    List<CaseInstance> cases = ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "full" }), 3, 77, 1000000);
                    CoreAssert.Equal(cases.Count, cases.Select(c => c.CaseId).Distinct().Count(), "unique case ids");
                    foreach (CaseInstance c in cases) CoreAssert.True(c.CaseId.StartsWith(c.TemplateId + "/", StringComparison.Ordinal), "case id " + c.CaseId + " must start with its template id");
                })
            });
        }

        private static async Task<string> Generate(int seed, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            List<CaseInstance> cases = ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { "full" }), 2, seed, 1000000);
            return JsonSerializer.Serialize(cases, WaffleJsonContext.Default.ListCaseInstance);
        }
    }
}

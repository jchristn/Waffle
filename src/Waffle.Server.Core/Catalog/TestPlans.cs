namespace Waffle.Server.Core.Catalog
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Suites;

    /// <summary>
    /// Finds out how many cases a run with default settings takes from each test.
    /// </summary>
    internal sealed class TestPlans
    {
        private const int _Kept = 4000;
        private readonly WaffleEvaluator _Evaluator;
        private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, TestPlan>> _Plans = new ConcurrentDictionary<string, IReadOnlyDictionary<string, TestPlan>>();

        /// <summary>
        /// Create.
        /// </summary>
        /// <param name="evaluator">Makes the cases.</param>
        internal TestPlans(WaffleEvaluator evaluator)
        {
            _Evaluator = Require.NotNull(evaluator, nameof(evaluator));
        }

        /// <summary>
        /// The tests of a dimension that ship with Waffle. The number of cases of a test depends on its neighbours.
        /// </summary>
        /// <param name="layer">Tests with the changes of a tenant.</param>
        /// <param name="dimension">Dimension.</param>
        /// <param name="seed">Seed.</param>
        /// <returns>Plans by test id. A test that is off has none.</returns>
        internal IReadOnlyDictionary<string, TestPlan> Of(FactoryLayer layer, string dimension, int seed)
        {
            Require.NotNull(layer, nameof(layer));
            Require.NotNull(dimension, nameof(dimension));
            List<LoadedSuite> suites = layer.Loaded.Suites.Where(s => s.Suite.Dimension == dimension).ToList();
            HashSet<string> ids = suites.SelectMany(s => s.Suite.Templates).Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
            string changes = String.Join("\n", layer.Changes.Values.Where(c => ids.Contains(c.TestId) && !layer.Problems.ContainsKey(c.TestId)).Select(c => c.TestId + " " + c.Hash).Order(StringComparer.Ordinal));
            return Known("builtIn\n" + dimension + "\n" + changes, layer.Loaded, suites, seed);
        }

        /// <summary>
        /// Own tests that were read alone.
        /// </summary>
        /// <param name="key">Something that is different for every text of the test.</param>
        /// <param name="loaded">Suites with nothing but these tests.</param>
        /// <param name="seed">Seed.</param>
        /// <returns>Plans by test id. A test that is off or makes no case has none.</returns>
        internal IReadOnlyDictionary<string, TestPlan> Of(string key, LoadedSuites loaded, int seed)
        {
            Require.NotBlank(key, nameof(key));
            Require.NotNull(loaded, nameof(loaded));
            return Known("own\n" + key, loaded, loaded.Suites, seed);
        }

        private IReadOnlyDictionary<string, TestPlan> Known(string key, LoadedSuites loaded, List<LoadedSuite> suites, int seed)
        {
            key += "\n" + seed.ToString(CultureInfo.InvariantCulture);
            if (_Plans.TryGetValue(key, out IReadOnlyDictionary<string, TestPlan>? known)) return known;
            Dictionary<string, TestPlan> ret = new Dictionary<string, TestPlan>(StringComparer.Ordinal);
            Selection selection = new Selection { Requested = "tests", Templates = suites.SelectMany(s => s.Suite.Templates).Select(t => t.Id).ToList(), Dimensions = suites.Select(s => s.Suite.Dimension).Distinct().ToList() };
            try
            {
                // Without a judge, as by default, a test that only a judge can score does not grow.
                CaseGeneration made = _Evaluator.GenerateCases(loaded, selection, new CaseTargets(), seed, Int32.MaxValue, c => c.Graders.Any(g => g.Type != "rubric"));
                foreach (IGrouping<string, CaseInstance> test in made.Cases.GroupBy(c => c.TemplateId, StringComparer.Ordinal))
                    ret[test.Key] = new TestPlan(test.Count(), test.Max(c => c.Origin == CaseOriginEnum.Own ? 0 : c.Variant + 1));
            }
            catch (WaffleException)
            {
                // A test that makes no case. Its problems say why.
            }
            if (_Plans.Count >= _Kept) _Plans.Clear();
            _Plans[key] = ret;
            return ret;
        }
    }
}

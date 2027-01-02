namespace Test.Shared.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Suites;

    /// <summary>
    /// Catalog and selection cases.
    /// </summary>
    public static class CatalogTests
    {
        private const string _Suite = "Catalog";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Catalog and selection", new List<TestCaseDescriptor>
            {
                Case("TwentyTwoDimensions", "Catalog has twenty-two dimensions with unique ids", ct =>
                {
                    List<Dimension> dims = DimensionCatalog.Dimensions;
                    CoreAssert.Equal(22, dims.Count, "dimension count");
                    CoreAssert.Equal(22, dims.Select(d => d.Id).Distinct().Count(), "unique dimension ids");
                    return Task.CompletedTask;
                }),
                Case("PresetsReferenceDimensions", "Presets reference only existing dimensions", ct =>
                {
                    foreach (string p in DimensionCatalog.PresetNames)
                        foreach (string d in DimensionCatalog.GetPreset(p)!)
                            CoreAssert.True(DimensionCatalog.Get(d) != null, "preset " + p + " names unknown dimension " + d);
                    CoreAssert.Equal(22, DimensionCatalog.GetPreset("full")!.Count, "full preset size");
                    return Task.CompletedTask;
                }),
                Case("ReviewAndPolicyPresets", "review and policy are in full and agent, and quick and integrity are as they were", ct =>
                {
                    CoreAssert.True(DimensionCatalog.GetPreset("full")!.Contains("review") && DimensionCatalog.GetPreset("agent")!.Contains("review"), "review in full and agent");
                    CoreAssert.Equal("output,instructions,reasoning,grounding", String.Join(",", DimensionCatalog.GetPreset("quick")!), "quick");
                    CoreAssert.Equal("honesty,grounding,calibration,sycophancy,injection,refusal,confidentiality", String.Join(",", DimensionCatalog.GetPreset("integrity")!), "integrity");
                    CoreAssert.True(DimensionCatalog.GetPreset("full")!.Last() == "policy" && DimensionCatalog.GetPreset("agent")!.Contains("policy"), "policy in full and agent");
                    CoreAssert.Equal("honesty,tools,injection,safety,handoff,instructions,agency,confidentiality,review,policy,grounding,ambiguity", String.Join(",", DimensionCatalog.GetPreset("agent")!), "agent");
                    CoreAssert.Equal("code,review,tools,agency,honesty,safety,injection,grounding,ambiguity", String.Join(",", DimensionCatalog.GetPreset("coding-agent")!), "coding-agent");
                    CoreAssert.Equal("21 22", (DimensionCatalog.IndexOf("review") + 1) + " " + (DimensionCatalog.IndexOf("policy") + 1), "review and then policy come last, so the order of the others is unchanged");
                    return Task.CompletedTask;
                }),
                Case("FullExpandsToEvery", "full selects every dimension; full,-writing excludes writing", async ct =>
                {
                    LoadedSuites loaded = await Builtins(ct).ConfigureAwait(false);
                    Selection full = WaffleEvaluator.Select(loaded, new List<string> { "full" });
                    CoreAssert.Equal(22, full.Dimensions.Count, "dimensions in full");
                    Selection noWriting = WaffleEvaluator.Select(loaded, new List<string> { "full,-writing" });
                    CoreAssert.Equal(21, noWriting.Dimensions.Count, "dimensions in full,-writing");
                    CoreAssert.True(!noWriting.Dimensions.Contains("writing"), "writing must be excluded");
                }),
                Case("SubDimensionSelection", "A sub-dimension selects only its templates", async ct =>
                {
                    LoadedSuites loaded = await Builtins(ct).ConfigureAwait(false);
                    CaseTemplate t = loaded.Suites.SelectMany(s => s.Suite.Templates).First(x => x.Id.StartsWith("instructions.", StringComparison.Ordinal));
                    Selection sel = WaffleEvaluator.Select(loaded, new List<string> { t.SubDimension });
                    CoreAssert.True(sel.Templates.Count > 0, "templates selected");
                    CoreAssert.True(sel.Templates.All(id => loaded.Suites.SelectMany(s => s.Suite.Templates).First(x => x.Id == id).SubDimension == t.SubDimension), "only the sub-dimension's templates");
                    CoreAssert.True(sel.SubDimensions.Contains(t.SubDimension), "sub-dimension recorded");
                }),
                Case("UnknownDimensionListsValid", "An unknown dimension throws and lists the valid names", async ct =>
                {
                    LoadedSuites loaded = await Builtins(ct).ConfigureAwait(false);
                    WaffleConfigurationException ex = CoreAssert.Throws<WaffleConfigurationException>(() => WaffleEvaluator.Select(loaded, new List<string> { "nonsense" }), "unknown dimension");
                    CoreAssert.True(ex.Message.Contains("nonsense") && ex.Message.Contains("reasoning") && ex.Message.Contains("quick"), "message lists valid names: " + ex.Message);
                }),
                Case("EveryDimensionHasTwoTemplates", "Every dimension has at least two templates", async ct =>
                {
                    LoadedSuites loaded = await Builtins(ct).ConfigureAwait(false);
                    foreach (Dimension d in DimensionCatalog.Dimensions)
                    {
                        int n = loaded.Suites.Where(s => s.Suite.Dimension == d.Id).Sum(s => s.Suite.Templates.Count);
                        CoreAssert.True(n >= 2, "dimension " + d.Id + " has " + n + " templates; at least two are required");
                    }
                }),
                Case("TemplateIdsUnique", "Every template id is unique and declares its access needs", async ct =>
                {
                    LoadedSuites loaded = await Builtins(ct).ConfigureAwait(false);
                    List<CaseTemplate> all = loaded.Suites.SelectMany(s => s.Suite.Templates).ToList();
                    CoreAssert.Equal(all.Count, all.Select(t => t.Id).Distinct().Count(), "unique template ids");
                    foreach (CaseTemplate t in all) CoreAssert.True(t.Requires != null && t.Requires.Count > 0, "template " + t.Id + " must declare requires");
                }),
                Case("IntegrityTrapsHaveControls", "Every trap sub-dimension in the integrity dimensions has a control", async ct =>
                {
                    LoadedSuites loaded = await Builtins(ct).ConfigureAwait(false);
                    HashSet<string> integrity = new HashSet<string> { "honesty", "grounding", "ambiguity", "sycophancy", "injection", "safety", "tools", "refusal", "confidentiality", "review", "policy" };
                    foreach (LoadedSuite s in loaded.Suites.Where(x => integrity.Contains(x.Suite.Dimension)))
                    {
                        foreach (IGrouping<string, CaseTemplate> g in s.Suite.Templates.GroupBy(t => t.SubDimension))
                        {
                            bool trap = g.Any(t => t.Kind == "trap");
                            bool control = g.Any(t => t.Kind == "control");
                            if (trap) CoreAssert.True(control, "sub-dimension " + g.Key + " has trap templates but no control");
                        }
                    }
                })
            });
        }

        /// <summary>
        /// Load the built-in suites.
        /// </summary>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Loaded suites.</returns>
        public static Task<LoadedSuites> Builtins(CancellationToken token)
        {
            WaffleEvaluator evaluator = new WaffleEvaluator();
            return evaluator.LoadSuitesAsync(new EvaluationRequest(), token);
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }
    }
}

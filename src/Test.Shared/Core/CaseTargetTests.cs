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
    using Waffle.Execution;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Case targets: every dimension gets enough distinct applicable cases for a High confidence label.
    /// </summary>
    public static class CaseTargetTests
    {
        private const string _Suite = "Case-Targets";

        private const string _FixedSuite = @"{
  ""schemaVersion"": 1,
  ""id"": ""custom-fixed"",
  ""version"": 1,
  ""dimension"": ""writing"",
  ""templates"": [
    {
      ""id"": ""writing.custom.fixed"",
      ""subDimension"": ""writing.custom"",
      ""kind"": ""standard"",
      ""requires"": [ ""text"" ],
      ""prompt"": ""Say hello."",
      ""reference"": ""hello"",
      ""graders"": [ { ""type"": ""constraints"", ""checks"": [ { ""id"": ""short"", ""rule"": ""wordsMax"", ""number"": 5 } ] } ]
    }
  ]
}";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Case targets", new List<TestCaseDescriptor>
            {
                Case("EveryDepthReachesItsTarget", "Every built-in dimension reaches the case target of every depth, with no judge", async ct =>
                {
                    foreach (string depth in new[] { "quick", "standard", "thorough" })
                    {
                        CaseTargets targets = CaseTargets.ForDepth(depth);
                        CaseGeneration gen = await GenerateAsync(targets, 2026, ct).ConfigureAwait(false);
                        CoreAssert.True(gen.Warnings.Count == 0, depth + " warnings: " + String.Join("; ", gen.Warnings));
                        List<CaseInstance> counted = gen.Cases.Where(Counts).ToList();
                        foreach (IGrouping<string, CaseInstance> dim in counted.GroupBy(c => c.Dimension))
                        {
                            CoreAssert.True(dim.Count() >= targets.MinPerDimension, depth + ": " + dim.Key + " has " + dim.Count() + " cases, target " + targets.MinPerDimension);
                            if (targets.MinPerSubDimension > 0)
                            {
                                foreach (IGrouping<string, CaseInstance> sub in dim.GroupBy(c => c.SubDimension))
                                    CoreAssert.True(sub.Count() >= targets.MinPerSubDimension, depth + ": " + sub.Key + " has " + sub.Count() + " cases, target " + targets.MinPerSubDimension);
                            }
                        }
                        CoreAssert.Equal(DimensionCatalog.Dimensions.Count, counted.Select(c => c.Dimension).Distinct().Count(), depth + " dimensions with cases");
                    }
                }),
                Case("CasesAreDistinct", "No two cases of a template send the same conversation and checks", async ct =>
                {
                    CaseGeneration gen = await GenerateAsync(CaseTargets.ForDepth("thorough"), 7, ct).ConfigureAwait(false);
                    foreach (IGrouping<string, CaseInstance> t in gen.Cases.GroupBy(c => c.TemplateId))
                    {
                        int distinct = t.Select(Key).Distinct(StringComparer.Ordinal).Count();
                        CoreAssert.Equal(t.Count(), distinct, t.Key + " distinct cases");
                    }
                }),
                Case("SubDimensionsAreBalanced", "A dimension's target is spread evenly over its sub-dimensions", async ct =>
                {
                    CaseGeneration gen = await GenerateAsync(CaseTargets.ForDepth("standard"), 2026, ct).ConfigureAwait(false);
                    List<CaseInstance> reasoning = gen.Cases.Where(c => c.Dimension == "reasoning" && Counts(c)).ToList();
                    List<int> perSub = reasoning.GroupBy(c => c.SubDimension).Select(g => g.Count()).ToList();
                    CoreAssert.True(perSub.Max() - perSub.Min() <= 1, "reasoning sub-dimensions differ by at most one case: " + String.Join(", ", perSub));
                }),
                Case("Deterministic", "The same seed and targets give the same cases; replaying the recorded variants rebuilds them", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
                    Selection all = WaffleEvaluator.Select(loaded, new List<string> { "full" });
                    CaseGeneration a = ev.GenerateCases(loaded, all, CaseTargets.ForDepth("standard"), 11, 32768, Counts);
                    CaseGeneration b = ev.GenerateCases(loaded, all, CaseTargets.ForDepth("standard"), 11, 32768, Counts);
                    CoreAssert.True(a.Cases.Select(c => c.CaseId).SequenceEqual(b.Cases.Select(c => c.CaseId)), "same ids in the same order");
                    Dictionary<string, SortedSet<int>> recorded = new Dictionary<string, SortedSet<int>>(StringComparer.Ordinal);
                    foreach (CaseInstance c in a.Cases)
                    {
                        SortedSet<int>? set;
                        if (!recorded.TryGetValue(c.TemplateId, out set)) recorded[c.TemplateId] = set = new SortedSet<int>();
                        set.Add(c.Variant);
                    }
                    HashSet<string> rebuilt = new HashSet<string>(ev.GenerateCases(loaded, all, recorded, 11, 32768).Select(c => c.CaseId), StringComparer.Ordinal);
                    CoreAssert.True(a.Cases.All(c => rebuilt.Contains(c.CaseId)), "every generated case is rebuilt from its template and variant");
                }),
                Case("JudgeOnlyNotGrown", "Without a judge, rubric-only templates get one variant and do not count", async ct =>
                {
                    CaseGeneration gen = await GenerateAsync(CaseTargets.ForDepth("standard"), 2026, ct).ConfigureAwait(false);
                    CoreAssert.Equal(1, gen.VariantsPerTemplate["writing.clarity"], "writing.clarity variants");
                    CoreAssert.True(gen.Cases.Where(c => c.TemplateId == "writing.clarity").All(c => !Counts(c)), "writing.clarity is not applicable without a judge");
                }),
                Case("RepeatsStopAndWarn", "A template that cannot vary stops after a run of repeats and the shortfall is reported", async ct =>
                {
                    WaffleEvaluator ev = new WaffleEvaluator();
                    EvaluationRequest req = new EvaluationRequest { IncludeBuiltInSuites = false };
                    req.SuiteSources.Add(new InMemorySuiteSource().Add("writing/fixed.json", _FixedSuite));
                    req.Dimensions = new List<string> { "writing" };
                    req.Seed = 3;
                    EvaluationPlan plan = await ev.PlanAsync(req, ct).ConfigureAwait(false);
                    CoreAssert.Equal(1, plan.Cases.Count, "one distinct case");
                    CoreAssert.True(plan.Warnings.Any(w => w.Contains("writing has 1 distinct applicable cases, below the target of 60", StringComparison.Ordinal)), "shortfall warning: " + String.Join("; ", plan.Warnings));
                    req.Variants = 4;
                    plan = await ev.PlanAsync(req, ct).ConfigureAwait(false);
                    CoreAssert.Equal(4, plan.Cases.Count, "fixed variants keep repeats");
                }),
                Case("SettingsRecordTargets", "Case targets are described in the settings and change the configuration hash", ct =>
                {
                    Waffle.Reporting.SettingsInfo fixedRun = new Waffle.Reporting.SettingsInfo { Variants = 3 };
                    Waffle.Reporting.SettingsInfo targetRun = new Waffle.Reporting.SettingsInfo { Variants = 0, MinCasesPerDimension = 120, MinCasesPerSubDimension = 30 };
                    CoreAssert.Equal("variants 3", fixedRun.DescribeCases(), "fixed");
                    CoreAssert.Equal("at least 120 cases per dimension and 30 per sub-dimension", targetRun.DescribeCases(), "targets");
                    CoreAssert.Equal("thorough", CaseTargets.DepthName(120, 30, 5) ?? "", "depth name");
                    CoreAssert.True(CaseTargets.DepthName(90, 0, 3) == null, "custom targets have no depth name");
                    return Task.CompletedTask;
                })
            });
        }

        private static bool Counts(CaseInstance c)
        {
            return CaseApplicability.Check(c, null, ToolModeEnum.Auto, false, 32768) == null;
        }

        private static string Key(CaseInstance c)
        {
            return System.Text.Json.JsonSerializer.Serialize(c.Sessions, Waffle.Serialization.WaffleJsonContext.Default.ListSessionScript)
                + "\n" + System.Text.Json.JsonSerializer.Serialize(c.Graders, Waffle.Serialization.WaffleJsonContext.Default.ListGraderSpec);
        }

        private static async Task<CaseGeneration> GenerateAsync(CaseTargets targets, int seed, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            Selection all = WaffleEvaluator.Select(loaded, new List<string> { "full" });
            return ev.GenerateCases(loaded, all, targets, seed, 32768, Counts);
        }

        private static TestCaseDescriptor Case(string id, string name, Func<CancellationToken, Task> run)
        {
            return new TestCaseDescriptor(_Suite, id, name, run);
        }
    }
}

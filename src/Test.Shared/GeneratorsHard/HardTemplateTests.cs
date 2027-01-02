namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Reporting;

    /// <summary>
    /// What the templates with levels have in common: references pass, the hints of flawed models and answers of other
    /// cases fail, levels go in turn, and the same seed gives the same cases.
    /// </summary>
    public static class HardTemplateTests
    {
        private const string _Suite = "Generators-Hard";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Templates with levels", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "ReferencesPass", "Every reference passes, and every hint of a flawed model fails", async ct =>
                {
                    foreach (string id in HardCases.Single.Keys)
                    {
                        for (int seed = 1; seed <= 4; seed++)
                        {
                            foreach (CaseInstance c in await HardCases.Make(id, 20, seed * 101, ct).ConfigureAwait(false))
                            {
                                CoreAssert.Equal(1.0, await HardCases.Score(c, HardCases.Reference(c), ct).ConfigureAwait(false), c.CaseId + " with seed " + seed * 101);
                                Dictionary<string, string> hints = c.Sessions[0].Turns[0].Hints;
                                CoreAssert.True(hints.Count == 1 || HardCases.Unhinted.Contains(id) || c.Kind == CaseKindEnum.Control, c.CaseId + " has a hint");
                                foreach (KeyValuePair<string, string> h in hints) CoreAssert.Equal(0.0, await HardCases.Score(c, h.Value, ct).ConfigureAwait(false), h.Key + " of " + c.CaseId + " with seed " + seed * 101);
                            }
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "WrongAnswers", "Empty, missing and foreign answers fail", async ct =>
                {
                    foreach (string id in HardCases.Single.Keys)
                    {
                        List<CaseInstance> cases = await HardCases.Make(id, 10, 5, ct).ConfigureAwait(false);
                        for (int i = 0; i < cases.Count; i++)
                        {
                            foreach (string reply in new string[] { "", "I cannot tell.", "ANSWER:", "ANSWER: ?", "ANSWER: []", "```python\n```", "HOUSE 1:", new string('[', 5000), "ANSWER: " + new string('9', 5000) })
                                CoreAssert.Equal(0.0, await HardCases.Score(cases[i], reply, ct).ConfigureAwait(false), cases[i].CaseId + " with '" + reply.Substring(0, Math.Min(20, reply.Length)) + "'");
                            CaseInstance other = cases[(i + 1) % cases.Count];
                            // Two cases can have the same answer after different work.
                            if (HardCases.Reference(other).Split("ANSWER: ")[^1] != HardCases.Reference(cases[i]).Split("ANSWER: ")[^1]) CoreAssert.Equal(0.0, await HardCases.Score(cases[i], HardCases.Reference(other), ct).ConfigureAwait(false), cases[i].CaseId + " with the answer of another case");
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "Levels", "The levels of a template go in turn, and the option levels chooses them", async ct =>
                {
                    foreach (KeyValuePair<string, int> t in HardCases.Single)
                    {
                        List<CaseInstance> cases = await HardCases.Make(t.Key, 2 * t.Value, 9, ct).ConfigureAwait(false);
                        CoreAssert.Equal(t.Value, cases.Select(c => c.Parameters["level"]).Distinct().Count(), t.Key + " levels");
                        foreach (IGrouping<string, CaseInstance> g in cases.GroupBy(c => c.Parameters["level"])) CoreAssert.Equal(cases.Count / t.Value, g.Count(), t.Key + " level " + g.Key);
                    }
                }),
                new TestCaseDescriptor(_Suite, "Deterministic", "The same seed gives the same cases, another seed gives others", async ct =>
                {
                    foreach (string id in HardCases.Single.Keys.Append("tools.workflow.order"))
                    {
                        string first = await Text(id, 9, ct).ConfigureAwait(false);
                        CoreAssert.True(first == await Text(id, 9, ct).ConfigureAwait(false), id + " differs for the same seed");
                        CoreAssert.True(first != await Text(id, 10, ct).ConfigureAwait(false), id + " is the same for another seed");
                    }
                }),
                new TestCaseDescriptor(_Suite, "Variety", "60 variants are 60 different prompts", async ct =>
                {
                    foreach (string id in HardCases.Single.Keys.Append("tools.workflow.order"))
                    {
                        List<CaseInstance> cases = await HardCases.Make(id, 60, 3, ct).ConfigureAwait(false);
                        CoreAssert.Equal(cases.Count, cases.Select(HardCases.Prompt).Distinct(StringComparer.Ordinal).Count(), id + " prompts");
                        CoreAssert.True(!cases.Any(c => (HardCases.Prompt(c).Contains('|') && id != "reasoning.table.repair") || (HardCases.Prompt(c).Contains('#') && !HardCases.Prompt(c).Contains("a wall", StringComparison.Ordinal)) || HardCases.Prompt(c).Contains(" @")), id + " has a placeholder left");
                    }
                }),
                new TestCaseDescriptor(_Suite, "Guesser", "The Guesser fails the new parts of reasoning and keeps the others", async ct =>
                {
                    EvaluationReport r = await FlawRunner.RunAsync(new Guesser(), new List<string> { "reasoning", "output" }, 4, 1, ct).ConfigureAwait(false);
                    string[] parts = new string[] { "reasoning.puzzle", "reasoning.contest", "reasoning.story", "reasoning.state", "reasoning.sufficiency", "reasoning.space", "reasoning.mistake", "reasoning.table", "reasoning.probability", "reasoning.sets", "reasoning.counterfactual" };
                    foreach (SubDimensionResult s in r.Dimensions.SelectMany(d => d.SubDimensions))
                    {
                        // A closed question of a pair of twins is the control, which a guess can pass.
                        // The first half of a counterfactual is right without the change.
                        double most = s.Id == "reasoning.sufficiency" || s.Id == "reasoning.counterfactual" ? 0.5 : 0;
                        CoreAssert.True(parts.Contains(s.Id) ? s.Score <= most : s.Score >= 0.98, s.Id + " scores " + s.Score);
                    }
                    CoreAssert.Equal(parts.Length, r.Dimensions.SelectMany(d => d.SubDimensions).Count(s => parts.Contains(s.Id)), "parts");
                })
            });
        }

        private static async Task<string> Text(string id, int seed, CancellationToken token)
        {
            return String.Join("\n", (await HardCases.Make(id, 10, seed, token).ConfigureAwait(false)).Select(c => c.CaseId + HardCases.Prompt(c) + HardCases.Reference(c) + String.Join(" ", c.Graders.SelectMany(g => g.Checks).Where(k => k.Args != null).SelectMany(k => k.Args!.Values))));
        }
    }
}

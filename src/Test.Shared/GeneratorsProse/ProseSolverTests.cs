namespace Test.Shared.GeneratorsProse
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Test.Shared.Core;
    using Test.Shared.KnownFlaw;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// A solver that reads only the conversation passes every prose template on every level, the references do too, and the cases differ.
    /// </summary>
    public static class ProseSolverTests
    {
        private const string _Suite = "Generators-Prose-Solver";
        private const int _Seeds = 200;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            foreach (string template in ProseKitForTests.Templates)
            {
                cases.Add(ProseKitForTests.Case(_Suite, template.Replace('.', '-'), template + ": the references and a solver that knows only the conversation pass " + _Seeds + " cases", async ct =>
                {
                    List<CaseInstance> all = await ProseKitForTests.CasesAsync(template, _Seeds, ct).ConfigureAwait(false);
                    foreach (BehaviorModel model in new BehaviorModel[] { new BehaviorModel(), new ProseSolver() })
                    {
                        List<string> wrong = (await ProseKitForTests.PlayAsync(all, model, ct).ConfigureAwait(false)).Where(r => r.Key < 1).Select(r => r.Value).ToList();
                        CoreAssert.True(wrong.Count < 1, model.Name + " misses " + wrong.Count + " of " + all.Count + ": " + String.Join("\n   ", wrong.Take(5)));
                    }
                    CoreAssert.True(all.All(c => !c.Parameters.ContainsKey("level")) || all.Select(c => c.Parameters["level"]).Distinct().Count() == 5, "every level must come up");
                    int distinct = all.Take(50).Select(c => String.Join("\n", c.Sessions.SelectMany(s => s.Turns).Select(t => t.User))).Distinct().Count();
                    CoreAssert.True(distinct >= 40, distinct + " distinct cases in 50 variants");
                }));
            }
            cases.Add(ProseKitForTests.Case(_Suite, "ConsistentIsTight", "ambiguity.consistent can always be met, and on the highest level at most two choices meet it", async ct =>
            {
                foreach (CaseInstance c in await ProseKitForTests.CasesAsync("ambiguity.consistent", _Seeds, ct).ConfigureAwait(false))
                {
                    int found = PoolReader.Solutions(c.Sessions[0].Turns[0].User, 50).Count;
                    CoreAssert.True(found > 0, c.CaseId + " cannot be met");
                    if (c.Parameters["level"] == "5") CoreAssert.True(found <= 2, c.CaseId + " has " + found + " solutions");
                }
            }));
            return new TestSuiteDescriptor(_Suite, "Prose templates: references and solver", cases);
        }
    }
}

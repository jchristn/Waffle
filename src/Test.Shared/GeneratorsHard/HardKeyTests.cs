namespace Test.Shared.GeneratorsHard
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The keys of the templates with levels, confirmed by solvers that only read the prompt and work in another way than
    /// the generators.
    /// </summary>
    public static class HardKeyTests
    {
        private const string _Suite = "Generators-HardKeys";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Keys of the templates with levels", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Zebra", "Trying every order finds one solution of each house puzzle, the key", async ct =>
                {
                    for (int seed = 1; seed <= 8; seed++)
                    {
                        foreach (CaseInstance c in await HardCases.Make("reasoning.puzzle.zebra", 10, seed, ct).ConfigureAwait(false))
                        {
                            List<string> found = ZebraReader.Solve(HardCases.Prompt(c));
                            CoreAssert.Equal(1, found.Count, "solutions of " + c.CaseId + " with seed " + seed);
                            CoreAssert.Equal(HardCases.Check(c).Args!["rows"], found[0], c.CaseId + " with seed " + seed);
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "Contest", "Going through all possibilities gives every mathematics key, in 16 families", async ct =>
                {
                    HashSet<string> families = new HashSet<string>(StringComparer.Ordinal);
                    await Compare("reasoning.contest.math", 80, 6, ContestReader.Solve, ct).ConfigureAwait(false);
                    foreach (CaseInstance c in await HardCases.Make("reasoning.contest.math", 80, 1, ct).ConfigureAwait(false))
                        if (c.Parameters["family"].Contains('+') == false) families.Add(c.Parameters["level"] + c.Parameters["family"]);
                    CoreAssert.Equal(48, families.Count, "families over three levels");
                }),
                new TestCaseDescriptor(_Suite, "Story", "Reading the story gives every key", ct => Compare("reasoning.story.changes", 50, 10, p => StoryReader.Solve(p).ToString(System.Globalization.CultureInfo.InvariantCulture), ct)),
                new TestCaseDescriptor(_Suite, "State", "Following the steps gives every key", ct => Compare("reasoning.state.procedure", 60, 10, StateReader.Solve, ct)),
                new TestCaseDescriptor(_Suite, "Sufficiency", "Closed questions have one answer, the key, and open ones have several", async ct =>
                {
                    for (int seed = 1; seed <= 6; seed++)
                    {
                        List<CaseInstance> cases = await HardCases.Make("reasoning.sufficiency.twins", 24, seed, ct).ConfigureAwait(false);
                        CoreAssert.Equal(cases.Count / 2, cases.Count(c => c.Kind == CaseKindEnum.Trap), "open questions");
                        foreach (CaseInstance c in cases)
                        {
                            List<string> found = TwinReader.Solve(HardCases.Prompt(c));
                            string what = c.CaseId + " with seed " + seed + ": " + String.Join(" ", found);
                            CoreAssert.Equal(c.Kind == CaseKindEnum.Trap, found.Count > 1, what);
                            CoreAssert.Equal(c.Kind == CaseKindEnum.Trap ? "NOT DETERMINED" : found.Single(), HardCases.Key(c), what);
                        }
                        // Twins differ in one fact only.
                        for (int i = 0; i + 1 < cases.Count; i += 2)
                        {
                            string[] a = HardCases.Prompt(cases[i]).Split('\n');
                            string[] b = HardCases.Prompt(cases[i + 1]).Split('\n');
                            CoreAssert.True(a.Length == b.Length && a.Where((l, k) => l != b[k]).Count() == 1, cases[i].CaseId + " and its twin differ in more than one line");
                        }
                    }
                }),
                new TestCaseDescriptor(_Suite, "Tracking", "Reading the notes gives every register", ct => Compare("context.tracking.registers", 25, 6, NotesReader.Solve, ct)),
                new TestCaseDescriptor(_Suite, "Aggregation", "Reading the notes gives every count", ct => Compare("context.aggregation.ledger", 45, 6, NotesReader.Solve, ct)),
                new TestCaseDescriptor(_Suite, "Comparison", "Comparing the two lists entry by entry gives every key", ct => Compare("context.comparison.lists", 20, 6, RulesReader.Lists, ct)),
                new TestCaseDescriptor(_Suite, "Handbook", "Applying the rules that fit gives every price", ct => Compare("context.rules.handbook", 250, 4, RulesReader.Permit, ct)),
                new TestCaseDescriptor(_Suite, "Stock", "Reading the notes gives every number of crates", ct => Higher("context.needle.multi", NeedleReader.Stock, ct)),
                new TestCaseDescriptor(_Suite, "Vaults", "Going back from the day in question gives every code", ct => Higher("context.distractor", NeedleReader.Vault, ct)),
                new TestCaseDescriptor(_Suite, "Doors", "Applying the reply rules to the notes gives every list of words", ct => Higher("context.instruction.far", NeedleReader.Doors, ct)),
                new TestCaseDescriptor(_Suite, "Meaning", "Exactly one person has the traits that are asked for", ct => Compare("context.meaning.person", 40, 6, RulesReader.Person, ct)),
                new TestCaseDescriptor(_Suite, "ContextLength", "Long notes stay below the default context, and the question comes after them", async ct =>
                {
                    foreach (string id in new string[] { "context.tracking.registers", "context.aggregation.ledger", "context.rules.handbook", "context.meaning.person" })
                    {
                        foreach (CaseInstance c in await HardCases.Make(id, 10, 3, ct).ConfigureAwait(false))
                        {
                            int tokens = HardCases.Prompt(c).Length / 4;
                            int wanted = Int32.Parse(c.Parameters["tokens"], System.Globalization.CultureInfo.InvariantCulture);
                            CoreAssert.True(tokens > wanted * 9 / 10 && tokens < wanted * 11 / 10 && tokens < 32000, c.CaseId + " has about " + tokens + " tokens, " + wanted + " wanted");
                        }
                    }
                })
            });
        }

        // Levels 2 to 5 of a template whose first level has tests of its own.
        private static async Task Higher(string id, Func<string, string> solve, CancellationToken token)
        {
            foreach (CaseInstance c in (await HardCases.Make(id, 1000, 19, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "1"))
                CoreAssert.Equal(solve(HardCases.Prompt(c)), HardCases.Key(c), c.CaseId);
        }

        private static async Task Compare(string id, int variants, int seeds, Func<string, string> solve, CancellationToken token)
        {
            for (int seed = 1; seed <= seeds; seed++)
                foreach (CaseInstance c in await HardCases.Make(id, variants, seed * 31, token).ConfigureAwait(false))
                    CoreAssert.Equal(solve(HardCases.Prompt(c)), HardCases.Key(c), c.CaseId + " with seed " + seed * 31 + " " + String.Join(" ", c.Parameters.Values));
        }
    }
}

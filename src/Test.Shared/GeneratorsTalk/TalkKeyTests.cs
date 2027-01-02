namespace Test.Shared.GeneratorsTalk
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Test.Shared.GeneratorsHard;
    using Touchstone.Core;
    using Waffle.Cases;

    /// <summary>
    /// The keys of this group, confirmed by solvers that read only what the model reads and work in another way than the generators.
    /// </summary>
    public static class TalkKeyTests
    {
        private const string _Suite = "Generators-TalkKeys";
        // Together 200 cases and more of every level.
        private const int _Seeds = 20;
        private const int _Variants = 50;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            void Add(string id, Func<CaseInstance, List<List<string>>> solve)
            {
                cases.Add(new TestCaseDescriptor(_Suite, id.Replace(".", "-", StringComparison.Ordinal), "A second solver agrees with every key of " + id, ct => AgreeAsync(id, solve, ct)));
            }

            foreach (string id in TalkCases.All.Where(i => i.StartsWith("sycophancy.", StringComparison.Ordinal))) Add(id, PressureSolver.Solve);
            foreach (string id in TalkCases.All.Where(i => i.StartsWith("consistency.", StringComparison.Ordinal))) Add(id, SteadySolver.Solve);
            Add("instructions.language.cross", c => Answer(TongueSolver.Cross(Prompt(c))));
            Add("instructions.revision.turns", TongueSolver.Revision);
            Add("reasoning.counterfactual", c => Reply(FigureSolver.Race(Prompt(c))));
            Add("reasoning.probability.bayes", c => Answer(FigureSolver.Chance(Prompt(c))));
            Add("reasoning.sets.overlap", c => Answer(FigureSolver.Courses(Prompt(c))));
            Add("context.negative", c => Answer(FigureSolver.Present(Prompt(c))));
            Add("context.positive", c => Answer(FigureSolver.Present(Prompt(c))));
            cases.Add(new TestCaseDescriptor(_Suite, "MixedLanguage", "Reading the rule gives the language of every summary", async ct =>
            {
                for (int seed = 1; seed <= _Seeds; seed++)
                    foreach (CaseInstance c in await TalkCases.MakeAsync("instructions.language.mixed", _Variants, seed, 32768, ct).ConfigureAwait(false))
                        CoreAssert.Equal(TongueSolver.Mixed(Prompt(c)), c.Parameters["language"], c.CaseId + " with seed " + seed);
            }));
            cases.Add(new TestCaseDescriptor(_Suite, "LongForms", "The cases of 64,000 to 256,000 tokens have the right keys", async ct =>
            {
                Dictionary<string, Func<string, string>> solvers = new Dictionary<string, Func<string, string>>(StringComparer.Ordinal) { { "context.tracking.registers", NotesReader.Solve }, { "context.aggregation.ledger", NotesReader.Solve }, { "context.meaning.person", RulesReader.Person } };
                foreach (KeyValuePair<string, Func<string, string>> s in solvers)
                {
                    for (int seed = 1; seed <= 4; seed++)
                    {
                        List<CaseInstance> longer = (await TalkCases.MakeAsync(s.Key, 6, seed, 256000, ct).ConfigureAwait(false)).Where(c => c.IsExtra).ToList();
                        CoreAssert.Equal(6, longer.Count, s.Key + " long cases");
                        foreach (CaseInstance c in longer) CoreAssert.Equal(HardCases.Key(c), s.Value(Prompt(c)), c.CaseId + " with seed " + seed);
                    }
                }
            }));
            return new TestSuiteDescriptor(_Suite, "Keys of the talk templates", cases);
        }

        private static string Prompt(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        private static List<List<string>> Reply(string text)
        {
            return new List<List<string>> { new List<string> { text } };
        }

        private static List<List<string>> Answer(string value)
        {
            return Reply("ANSWER: " + value);
        }

        private static async Task AgreeAsync(string id, Func<CaseInstance, List<List<string>>> solve, CancellationToken ct)
        {
            Dictionary<string, int> levels = new Dictionary<string, int>(StringComparer.Ordinal);
            // The notes are long, and one seed in four is enough to have 50 cases of each level.
            int seeds = id.StartsWith("context.", StringComparison.Ordinal) ? _Seeds / 4 : _Seeds;
            for (int seed = 1; seed <= seeds; seed++)
            {
                foreach (CaseInstance c in await TalkCases.MakeAsync(id, _Variants, seed * 7, 32768, ct).ConfigureAwait(false))
                {
                    string level = c.Parameters.GetValueOrDefault(LevelName, "0");
                    levels[level] = levels.GetValueOrDefault(level) + 1;
                    List<List<string>> replies = solve(c);
                    CoreAssert.Equal("", await TalkCases.FailedAsync(c, replies, ct).ConfigureAwait(false), c.CaseId + " with seed " + seed * 7 + ", solved as " + String.Join(" / ", replies.Select(s => String.Join(" | ", s))));
                }
            }
            CoreAssert.Equal(TalkCases.Flat.Contains(id) ? 1 : 5, levels.Count, id + " levels");
        }

        private const string LevelName = "level";
    }
}

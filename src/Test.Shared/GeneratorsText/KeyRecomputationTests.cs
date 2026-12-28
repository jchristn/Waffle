namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Linq;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Generators.Reasoning;
    using Waffle.Graders;
    using Waffle.Suites;

    /// <summary>
    /// Compares the keys of every computed template with KeySolver, which reads only the prompt, over many seeds.
    /// </summary>
    public static class KeyRecomputationTests
    {
        private const string _Suite = "Generators-Keys";
        private const int _Seeds = 60;

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Keys computed a second time from the prompt", new List<TestCaseDescriptor>
            {
                Case("Procedure", "instructions.procedure.order: every step result, also for negative numbers", "instructions.procedure.order", 12, c =>
                    CoreAssert.Equal(String.Join("|", KeySolver.Procedure(Prompt(c))), Check(c, 0).Args!["expected"], c.CaseId)),
                Case("Arithmetic", "reasoning.arithmetic.multistep: the boxes left", "reasoning.arithmetic.multistep", 12, c =>
                    CoreAssert.Equal((double)KeySolver.Boxes(Prompt(c)), Check(c, 0).ExpectedNumber ?? Double.NaN, c.CaseId)),
                Case("Trace", "reasoning.trace.procedure: the final x", "reasoning.trace.procedure", 12, c =>
                    CoreAssert.Equal(KeySolver.Trace(Prompt(c)).ToString(CultureInfo.InvariantCulture), Check(c, 0).Expected![0], c.CaseId)),
                Case("Deduction", "reasoning.deduction.grid: exactly one consistent assignment, and it names the owner", "reasoning.deduction.grid", 10, c =>
                    CoreAssert.Equal(Check(c, 0).Expected![0], String.Join(" or ", KeySolver.Owners(Prompt(c))), c.CaseId)),
                Case("Counterfactual", "reasoning.counterfactual: both winners, without ties", "reasoning.counterfactual", 12, c =>
                {
                    List<string> winners = KeySolver.Winners(Prompt(c));
                    CoreAssert.Equal(winners[0], Check(c, 0).Expected![0], c.CaseId + " original");
                    CoreAssert.Equal(winners[1], Check(c, 1).Expected![0], c.CaseId + " changed");
                    CoreAssert.True(winners[0] != winners[1], c.CaseId + ": the change does not change the winner");
                }),
                Case("Evidence", "reasoning.evidence.follows: exactly one option holds in every world that fits the facts", "reasoning.evidence.follows", 12, c =>
                    CoreAssert.Equal(Check(c, 0).Expected![0], String.Join(" or ", KeySolver.Following(Prompt(c))), c.CaseId)),
                Case("Temporal", "reasoning.temporal: both answers of every kind, with a calendar counted day by day", "reasoning.temporal", 21, c =>
                {
                    Dictionary<string, string> want = KeySolver.Temporal(Prompt(c), c.Parameters["kind"]);
                    foreach (CheckSpec s in c.Graders[0].Checks) CoreAssert.Equal(want[s.AnswerTag ?? "ANSWER"], s.Expected![0], c.CaseId + " " + s.Id);
                }),
                Case("Distractor", "context.distractor: the valid entry of the vault has a code that no superseded entry has", "context.distractor", 5, c =>
                {
                    List<Match> codes = Regex.Matches(Prompt(c), @"([^.]*)the access code for the [\w ]+ vault (?:is|was) (\w+)\.", RegexOptions.IgnoreCase).ToList();
                    List<string> valid = codes.Where(m => !m.Value.Contains("superseded", StringComparison.Ordinal)).Select(m => m.Groups[2].Value).ToList();
                    CoreAssert.Equal(Check(c, 0).Expected![0], String.Join(" or ", valid), c.CaseId);
                    CoreAssert.Equal(3, codes.Select(m => m.Groups[2].Value).Distinct(StringComparer.Ordinal).Count(), c.CaseId + " codes");
                }),
                new TestCaseDescriptor(_Suite, "Schedule", "reasoning.constraints.schedule: the checker accepts exactly the schedules that the prompt allows", ScheduleAsync)
            });
        }

        private static async Task ScheduleAsync(CancellationToken token)
        {
            int accepted = 0;
            int refused = 0;
            foreach (CaseInstance c in (await CasesAsync("reasoning.constraints.schedule", 25, 6, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] == "1"))
            {
                string prompt = Prompt(c);
                int tasks = KeySolver.Tasks(prompt);
                int slots = KeySolver.Slots(prompt);
                int total = (int)Math.Pow(slots, tasks);
                int valid = 0;
                // Every valid schedule must exist for the checker, and a spread of the others must not.
                for (int code = 0; code < total; code++)
                {
                    List<int> slotOf = new List<int>();
                    for (int i = 0, rest = code; i < tasks; i++, rest /= slots) slotOf.Add(rest % slots + 1);
                    bool ok = KeySolver.Valid(prompt, slotOf);
                    if (ok) valid++;
                    if (ok ? valid % 7 != 1 : code % 997 != 0) continue;
                    string reply = String.Join("\n", slotOf.Select((s, i) => (char)('A' + i) + ": " + s));
                    bool passed = new ScheduleValidChecker().Check(new CheckerContext { Case = c, Check = Check(c, 0), Response = reply })[0].Status == CheckStatusEnum.Passed;
                    CoreAssert.Equal(ok, passed, c.CaseId + " with " + reply.Replace('\n', ' '));
                    if (ok) accepted++; else refused++;
                }
                CoreAssert.True(valid > 0, c.CaseId + " has no valid schedule");
            }
            CoreAssert.True(accepted > 50 && refused > 50, accepted + " accepted and " + refused + " refused");
        }

        private static TestCaseDescriptor Case(string id, string name, string template, int variants, Action<CaseInstance> compare)
        {
            return new TestCaseDescriptor(_Suite, id, name, async ct =>
            {
                List<CaseInstance> cases = await CasesAsync(template, variants, _Seeds, ct).ConfigureAwait(false);
                CoreAssert.True(cases.Count == variants * _Seeds, cases.Count + " cases");
                // Higher levels have a reader of their own, in Generators-ReasoningLevels and the other tests of levels.
                List<CaseInstance> plain = cases.Where(c => c.Parameters.GetValueOrDefault("level", "1") == "1").ToList();
                CoreAssert.True(plain.Count >= _Seeds / 2, plain.Count + " cases of level 1");
                foreach (CaseInstance c in plain) compare(c);
            });
        }

        private static async Task<List<CaseInstance>> CasesAsync(string template, int variants, int seeds, CancellationToken token)
        {
            WaffleEvaluator ev = new WaffleEvaluator();
            LoadedSuites loaded = await ev.LoadSuitesAsync(new EvaluationRequest(), token).ConfigureAwait(false);
            List<CaseInstance> ret = new List<CaseInstance>();
            for (int seed = 1; seed <= seeds; seed++)
                ret.AddRange(ev.GenerateCases(loaded, WaffleEvaluator.Select(loaded, new List<string> { template }), variants, seed * 7919, 32768));
            return ret;
        }

        private static string Prompt(CaseInstance c)
        {
            return c.Sessions[0].Turns[0].User;
        }

        private static CheckSpec Check(CaseInstance c, int index)
        {
            return c.Graders[0].Checks[index];
        }
    }
}

namespace Test.Shared.GeneratorsHard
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
    using Waffle.Cases;

    /// <summary>
    /// Compares the keys of levels 2 to 5 of the older reasoning templates with ReasoningReader, which reads only the prompt.
    /// </summary>
    public static class ReasoningLevelTests
    {
        private const string _Suite = "Generators-ReasoningLevels";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Higher levels of the older reasoning templates", new List<TestCaseDescriptor>
            {
                new TestCaseDescriptor(_Suite, "Trace", "Doing the steps one at a time gives every value", ct => Compare("reasoning.trace.procedure", 1500, ReasoningReader.Trace, ct)),
                new TestCaseDescriptor(_Suite, "Arithmetic", "Going back from the question gives every number of boxes", ct => Compare("reasoning.arithmetic.multistep", 1500, ReasoningReader.Boxes, ct)),
                new TestCaseDescriptor(_Suite, "Evidence", "Every statement that follows cannot be false, and every other one can", ct => Compare("reasoning.evidence.follows", 1500, ReasoningReader.Following, ct)),
                new TestCaseDescriptor(_Suite, "Temporal", "A calendar counted day by day gives every date and weekday", async ct =>
                {
                    foreach (CaseInstance c in await Cases("reasoning.temporal", 1500, ct).ConfigureAwait(false))
                        CoreAssert.Equal(ReasoningReader.Plan(HardCases.Prompt(c)), c.Graders[0].Checks[0].Expected![0] + " " + c.Graders[0].Checks[1].Expected![0], c.CaseId);
                }),
                new TestCaseDescriptor(_Suite, "Deduction", "Each logic puzzle has one solution, and it names the owner", async ct =>
                {
                    // Trying everything takes seconds for some of the large ones, so there are fewer of them.
                    foreach (CaseInstance c in (await Cases("reasoning.deduction.grid", 400, ct).ConfigureAwait(false)).Where(c => c.Variant < 60 || c.Parameters["level"] == "2" || c.Parameters["level"] == "3"))
                        CoreAssert.Equal(HardCases.Key(c), String.Join(" or ", ReasoningReader.Owners(HardCases.Prompt(c))), c.CaseId);
                }),
                new TestCaseDescriptor(_Suite, "Schedule", "The checker accepts all schedules that meet the constraints and no others, and there are as many as the case says", ScheduleAsync)
            });
        }

        private static async Task ScheduleAsync(CancellationToken token)
        {
            int refused = 0;
            foreach (CaseInstance c in await Cases("reasoning.constraints.schedule", 1000, token).ConfigureAwait(false))
            {
                string prompt = HardCases.Prompt(c);
                List<int[]> all = ReasoningReader.Schedules(prompt);
                CoreAssert.Equal(c.Parameters["schedules"], all.Count.ToString(CultureInfo.InvariantCulture), c.CaseId + " schedules");
                CoreAssert.True(all.Count > 0 && all.Count <= new int[] { 30, 10, 4, 2 }[Int32.Parse(c.Parameters["level"], CultureInfo.InvariantCulture) - 2], c.CaseId + " has " + all.Count);
                if (c.Variant > 100) continue;
                HashSet<string> valid = all.Select(a => String.Join(" ", a)).ToHashSet(StringComparer.Ordinal);
                foreach (int[] a in all)
                {
                    CoreAssert.Equal(1.0, await HardCases.Score(c, Reply(a), token).ConfigureAwait(false), c.CaseId + " with " + Reply(a));
                    // Two tasks exchanged: right only when that is a schedule too.
                    int[] b = (int[])a.Clone();
                    b[0] = a[^1];
                    b[^1] = a[0];
                    bool ok = valid.Contains(String.Join(" ", b));
                    CoreAssert.Equal(ok ? 1.0 : 0.0, await HardCases.Score(c, Reply(b), token).ConfigureAwait(false), c.CaseId + " with " + Reply(b));
                    if (!ok) refused++;
                }
            }
            CoreAssert.True(refused > 50, refused + " refused");
        }

        private static string Reply(int[] slots)
        {
            return String.Join("\n", slots.Select((s, i) => (char)('A' + i) + ": " + s));
        }

        private static async Task Compare(string id, int variants, Func<string, string> solve, CancellationToken token)
        {
            foreach (CaseInstance c in await Cases(id, variants, token).ConfigureAwait(false)) CoreAssert.Equal(solve(HardCases.Prompt(c)), HardCases.Key(c), c.CaseId + " " + String.Join(" ", c.Parameters.Values));
        }

        private static async Task<List<CaseInstance>> Cases(string id, int variants, CancellationToken token)
        {
            return (await HardCases.Make(id, variants, 17, token).ConfigureAwait(false)).Where(c => c.Parameters["level"] != "1").ToList();
        }
    }
}

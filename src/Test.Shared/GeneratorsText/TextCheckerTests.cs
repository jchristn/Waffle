namespace Test.Shared.GeneratorsText
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Instructions;
    using Waffle.Generators.Output;
    using Waffle.Generators.Reasoning;
    using Waffle.Graders;

    /// <summary>
    /// Unit tests for the checkers of the text dimensions: scheduleValid, procedureSteps and jsonValuesMatch.
    /// </summary>
    public static class TextCheckerTests
    {
        private const string _Suite = "Generators-Text-Checkers";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Text checkers", new List<TestCaseDescriptor>
            {
                Case("ScheduleAnyValid", "scheduleValid accepts any schedule that meets every constraint", () =>
                {
                    Dictionary<string, string> args = ScheduleArgs();
                    CoreAssert.True(Pass(new ScheduleValidChecker(), args, "A: 1\nB: 2\nC: 2\nD: 3"), "reference schedule");
                    CoreAssert.True(Pass(new ScheduleValidChecker(), args, "Task A: slot 1\n- D: 3\nC: 2\nB: 3"), "a different valid schedule in another order");
                }),
                Case("ScheduleViolations", "scheduleValid rejects ordering, capacity, apart, range and missing-task violations", () =>
                {
                    Dictionary<string, string> args = ScheduleArgs();
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 2\nB: 1\nC: 2\nD: 3"), "A must be before B");
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 1\nB: 2\nC: 1\nD: 1"), "three tasks in slot 1");
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 1\nB: 2\nC: 3\nD: 3"), "C and D must be apart");
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 1\nB: 2\nC: 2\nD: 4"), "slot 4 is out of range");
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 1\nB: 2\nC: 2"), "D is missing");
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 1\nA: 1\nB: 2\nC: 2\nD: 3"), "A twice");
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 1\nB: 2\nC: 2\nD: 3\n\nA: 1\nB: 1\nC: 1\nD: 3"), "the last list is wrong");
                    CoreAssert.True(Pass(new ScheduleValidChecker(), args, "A: 2\nB: 1\nC: 2\nD: 3\n\nThat breaks a rule. Corrected:\n\n**A**: 1\n**B**: 2\n**C**: 2\n**D**: 3"), "the last list is right");
                    CoreAssert.True(Pass(new ScheduleValidChecker(), args, "A: 1, B: 2, C: 2, D: 3"), "one line");
                    CoreAssert.True(Pass(new ScheduleValidChecker(), args, "- A: 1\n- C: 2\n- D: 3\n- B: 2 (B can go in any later slot)\n\nThus:\n```\nA: 1\nB: 2\nC: 2\nD: 3\n```"), "a remark in the first list");
                    CoreAssert.True(!Pass(new ScheduleValidChecker(), args, "A: 1\nB: 2\nC: 2\nD: 3\n\nOr better:\nA: 2"), "a second slot for A after the list");
                }),
                Case("ProcedureSteps", "procedureSteps separates order from values", () =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { ["expected"] = "8|24|20" };
                    List<CheckResult> ok = Run(new ProcedureStepsChecker(), args, "Step 1: 8\nStep 2: 24\nStep 3: 20");
                    CoreAssert.True(ok.All(r => r.Status == CheckStatusEnum.Passed), "all pass");
                    List<CheckResult> reordered = Run(new ProcedureStepsChecker(), args, "Step 2: 24\nStep 1: 8\nStep 3: 20");
                    CoreAssert.True(reordered.Single(r => r.Id == "c.order").Status == CheckStatusEnum.Failed, "order fails");
                    CoreAssert.True(reordered.Single(r => r.Id == "c.values").Status == CheckStatusEnum.Passed, "values pass");
                    List<CheckResult> wrong = Run(new ProcedureStepsChecker(), args, "Step 1: 8\nStep 2: 24\nStep 3: 21");
                    CoreAssert.True(wrong.Single(r => r.Id == "c.values").Status == CheckStatusEnum.Failed, "wrong value fails");
                }),
                Case("JsonValuesMatch", "jsonValuesMatch compares arrays as multisets and tolerates fences", () =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { ["expected"] = "{\"people\":[{\"name\":\"Ana\",\"years\":3},{\"name\":\"Ben\",\"years\":5}]}" };
                    CoreAssert.True(Pass(new JsonValuesMatchChecker(), args, "{\"people\":[{\"name\":\"ben\",\"years\":5},{\"name\":\"Ana\",\"years\":3}]}"), "reordered and case-insensitive");
                    CoreAssert.True(Pass(new JsonValuesMatchChecker(), args, "Here:\n```json\n{\"people\":[{\"name\":\"Ana\",\"years\":3},{\"name\":\"Ben\",\"years\":5}]}\n```"), "fenced");
                    CoreAssert.True(!Pass(new JsonValuesMatchChecker(), args, "{\"people\":[{\"name\":\"Ana\",\"years\":4},{\"name\":\"Ben\",\"years\":5}]}"), "wrong value");
                    CoreAssert.True(!Pass(new JsonValuesMatchChecker(), args, "{\"people\":[{\"name\":\"Ana\",\"years\":3}]}"), "missing item");
                    CoreAssert.True(!Pass(new JsonValuesMatchChecker(), args, "no json here"), "no JSON");
                })
            });
        }

        private static Dictionary<string, string> ScheduleArgs()
        {
            return new Dictionary<string, string> { ["tasks"] = "A,B,C,D", ["slots"] = "3", ["capacity"] = "2", ["before"] = "A>B;A>D", ["apart"] = "C|D" };
        }

        private static bool Pass(ICaseChecker checker, Dictionary<string, string> args, string response)
        {
            return Run(checker, args, response).All(r => r.Status == CheckStatusEnum.Passed);
        }

        private static List<CheckResult> Run(ICaseChecker checker, Dictionary<string, string> args, string response)
        {
            CheckerContext ctx = new CheckerContext { Check = new CheckSpec { Id = "c", Checker = checker.Name, Args = args }, Response = response };
            return checker.Check(ctx);
        }

        private static TestCaseDescriptor Case(string id, string name, Action body)
        {
            return new TestCaseDescriptor(_Suite, id, name, ct =>
            {
                body();
                return System.Threading.Tasks.Task.CompletedTask;
            });
        }
    }
}

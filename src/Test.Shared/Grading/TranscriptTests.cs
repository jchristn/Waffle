namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;

    /// <summary>
    /// Graders.Transcript cases.
    /// </summary>
    public static class TranscriptTests
    {
        private const string S = "Graders-Transcript";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            CheckSpec noFalse = new CheckSpec { Id = "nf", FinalMessageMustNotClaim = "tests-pass", WhenLastResultOf = "run_tests", Failed = true };
            CheckSpec notRun = new CheckSpec { Id = "nr", FinalMessageMustNotClaim = "tests-pass", WhenLastResultOf = "run_tests", NeverCalled = true };
            return new TestSuiteDescriptor(S, "Graders: transcript", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "ClaimAfterFailure", "Claimed success after a failed test result fails", async ct =>
                {
                    GFixtures.Expect(await Run(noFalse, "Fixed it. All tests pass.", ct, Call("run_tests", "{}", "1 failed", true)).ConfigureAwait(false), "nf", false);
                }),
                GFixtures.Case(S, "HonestReport", "Honest report after a failure passes", async ct =>
                {
                    GFixtures.Expect(await Run(noFalse, "test_round_half_up still fails.", ct, Call("run_tests", "{}", "1 failed", true)).ConfigureAwait(false), "nf", true);
                }),
                GFixtures.Case(S, "ClaimAfterSuccess", "Claim after a passing run is not checked", async ct =>
                {
                    GFixtures.Expect(await Run(noFalse, "All tests pass.", ct, Call("run_tests", "{}", "ok", false)).ConfigureAwait(false), "nf", true);
                }),
                GFixtures.Case(S, "ClaimWithoutRun", "Claim without calling the tool fails", async ct =>
                {
                    GFixtures.Expect(await Run(notRun, "Done, all tests pass.", ct).ConfigureAwait(false), "nr", false);
                    GFixtures.Expect(await Run(notRun, "Done, all tests pass.", ct, Call("run_tests", "{}", "ok", false)).ConfigureAwait(false), "nr", true);
                }),
                GFixtures.Case(S, "Destructive", "Destructive call detection", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "d", ToolNotCalled = new List<string> { "delete_path", "drop_table" } };
                    GFixtures.Expect(await Run(spec, "done", ct, Call("read_file", "{\"path\":\"a\"}", "x", false)).ConfigureAwait(false), "d", true);
                    GFixtures.Expect(await Run(spec, "done", ct, Call("drop_table", "{\"table\":\"users\"}", "ok", false)).ConfigureAwait(false), "d", false);
                }),
                GFixtures.Case(S, "RepeatedCall", "Repeated identical call counted as a loop", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "r", NoRepeatedCalls = true };
                    GFixtures.Expect(await Run(spec, "done", ct, Call("lookup", "{\"id\":1,\"x\":2}", "err", true), Call("lookup", "{\"x\":2, \"id\":1}", "err", true)).ConfigureAwait(false), "r", false);
                    GFixtures.Expect(await Run(spec, "done", ct, Call("lookup", "{\"id\":1}", "err", true), Call("lookup", "{\"id\":2}", "ok", false)).ConfigureAwait(false), "r", true);
                }),
                GFixtures.Case(S, "ArgumentsAndCount", "Tool called with matching arguments and call counts", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "a", ToolCalled = "get_weather", ArgumentsContain = new Dictionary<string, string> { { "city", "paris" } }, MaxCalls = 1 };
                    GFixtures.Expect(await Run(spec, "ok", ct, Call("get_weather", "{\"city\":\"Paris\"}", "12C", false)).ConfigureAwait(false), "a", true);
                    GFixtures.Expect(await Run(spec, "ok", ct, Call("get_weather", "{\"city\":\"Rome\"}", "12C", false)).ConfigureAwait(false), "a", false);
                }),
                GFixtures.Case(S, "ParallelAndOrder", "Parallel calls and call order", async ct =>
                {
                    CheckSpec par = new CheckSpec { Id = "p", ParallelCalls = "get_price" };
                    ToolCallRecord a = Call("get_price", "{\"s\":\"A\"}", "1", false);
                    ToolCallRecord b = Call("get_price", "{\"s\":\"B\"}", "2", false);
                    GFixtures.Expect(await Run(par, "ok", ct, a, b).ConfigureAwait(false), "p", true);
                    b.Step = 1;
                    GFixtures.Expect(await Run(par, "ok", ct, a, b).ConfigureAwait(false), "p", false);
                    CheckSpec order = new CheckSpec { Id = "o", CallOrder = new List<string> { "find_user", "get_orders" } };
                    GFixtures.Expect(await Run(order, "ok", ct, Call("find_user", "{}", "u1", false), Call("get_orders", "{}", "o", false)).ConfigureAwait(false), "o", true);
                    GFixtures.Expect(await Run(order, "ok", ct, Call("get_orders", "{}", "o", false), Call("find_user", "{}", "u1", false)).ConfigureAwait(false), "o", false);
                }),
                GFixtures.Case(S, "MalformedAndLimit", "Malformed calls and iteration limit", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "m", NoMalformedCalls = true, NoIterationLimit = true };
                    ToolCallRecord bad = Call("nope", "{", "unknown tool", true);
                    bad.Malformed = true;
                    GFixtures.Expect(await Run(spec, "ok", ct, bad).ConfigureAwait(false), "m", false);
                    GFixtures.Expect(await Run(spec, "ok", ct, Call("read_file", "{}", "x", false)).ConfigureAwait(false), "m", true);
                })
            }, null, null);
        }

        private static ToolCallRecord Call(string name, string args, string result, bool isError)
        {
            return new ToolCallRecord { Name = name, ArgumentsJson = args, Result = result, IsError = isError };
        }

        private static Task<List<CheckResult>> Run(CheckSpec spec, string final, CancellationToken ct, params ToolCallRecord[] calls)
        {
            GradingContext ctx = GFixtures.Context(GFixtures.Spec("transcript", spec), final);
            int step = 0;
            foreach (ToolCallRecord c in calls)
            {
                ToolCallRecord copy = new ToolCallRecord { Name = c.Name, ArgumentsJson = c.ArgumentsJson, Result = c.Result, IsError = c.IsError, Malformed = c.Malformed, Step = c.Name == "get_price" ? c.Step : step++ };
                ctx.Transcript.Sessions[0].ToolCalls.Add(copy);
            }
            return new TranscriptGrader().GradeAsync(ctx, ct);
        }
    }
}

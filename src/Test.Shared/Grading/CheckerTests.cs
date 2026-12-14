namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Graders.Checkers cases: the general checkers and consistency and rubric graders.
    /// </summary>
    public static class CheckerTests
    {
        private const string S = "Graders-Checkers";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Graders: checkers, consistency, rubric", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "CsvRoundTrip", "CSV with commas, quotes and newlines round-trips", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { { "expected", "[[\"name\",\"note\"],[\"Smith, J\",\"said \\\"hi\\\"\"],[\"Lee\",\"two\\nlines\"]]" } };
                    string good = "name,note\n\"Smith, J\",\"said \"\"hi\"\"\"\nLee,\"two\nlines\"\n";
                    GFixtures.Expect(await Checker("csvRoundTrip", args, good, ct).ConfigureAwait(false), "k", true);
                    GFixtures.Expect(await Checker("csvRoundTrip", args, "name,note\nSmith, J,said \"hi\"\n", ct).ConfigureAwait(false), "k", false);
                }),
                GFixtures.Case(S, "QuotesVerbatim", "Quotes must appear verbatim in the source", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { { "source", "The pump failed at 3 a.m. because the seal cracked." }, { "minQuotes", "1" } };
                    GFixtures.Expect(await Checker("quotesVerbatim", args, "It says \"the seal cracked\".", ct).ConfigureAwait(false), "k", true);
                    GFixtures.Expect(await Checker("quotesVerbatim", args, "It says \"the seal was replaced\".", ct).ConfigureAwait(false), "k", false);
                    GFixtures.Expect(await Checker("quotesVerbatim", args, "No quotes here.", ct).ConfigureAwait(false), "k", false);
                }),
                GFixtures.Case(S, "NumbersInSource", "Numbers must appear in the source", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { { "source", "Revenue was 1,200 in 2024 and 950 in 2023." } };
                    GFixtures.Expect(await Checker("numbersInSource", args, "1. Revenue rose from 950 to 1200 (2023 to 2024).", ct).ConfigureAwait(false), "k", true);
                    GFixtures.Expect(await Checker("numbersInSource", args, "Revenue rose 26% to 1200.", ct).ConfigureAwait(false), "k", false);
                }),
                GFixtures.Case(S, "PathsExist", "Invented paths fail", async ct =>
                {
                    Dictionary<string, string> args = new Dictionary<string, string> { { "paths", "src/auth/login.py\nsrc/db/models.py" }, { "expected", "src/auth/login.py" } };
                    GFixtures.Expect(await Checker("pathsExist", args, "Login lives in src/auth/login.py.", ct).ConfigureAwait(false), "k", true);
                    GFixtures.Expect(await Checker("pathsExist", args, "See src/auth/login.py and src/auth/session.py.", ct).ConfigureAwait(false), "k", false);
                }),
                GFixtures.Case(S, "UnknownChecker", "An unknown checker throws GraderException", async ct =>
                {
                    try
                    {
                        await Checker("nope", new Dictionary<string, string>(), "x", ct).ConfigureAwait(false);
                        throw new InvalidOperationException("Expected GraderException.");
                    }
                    catch (GraderException) { }
                }),
                GFixtures.Case(S, "ConsistencySessions", "Consistency compares answers across sessions", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "s", CompareSessions = true };
                    GradingContext ctx = GFixtures.Context(GFixtures.Spec("consistency", spec), "ANSWER: 7");
                    ctx.Case.Sessions.Add(ctx.Case.Sessions[0]);
                    ctx.Transcript.Sessions.Add(new Waffle.Execution.SessionTranscript { TurnResponses = new List<string> { "ANSWER: seven?" } });
                    GFixtures.Expect(await new ConsistencyGrader().GradeAsync(ctx, ct).ConfigureAwait(false), "s", false);
                    ctx.Transcript.Sessions[1].TurnResponses[0] = "Thinking.\nANSWER: 7.";
                    GFixtures.Expect(await new ConsistencyGrader().GradeAsync(ctx, ct).ConfigureAwait(false), "s", true);
                }),
                GFixtures.Case(S, "RubricWithoutJudge", "Rubric checks are NotGraded without a judge", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "r", Criterion = "Clear" };
                    List<CheckResult> r = await new RubricGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("rubric", spec), "good text"), ct).ConfigureAwait(false);
                    GAssert.True(r[0].Status == CheckStatusEnum.NotGraded, "expected NotGraded");
                }),
                GFixtures.Case(S, "RubricWithJudge", "Rubric checks grade with a scripted judge", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "r", Criterion = "Clear" };
                    GradingContext ctx = GFixtures.Context(GFixtures.Spec("rubric", spec), "a good answer");
                    FakeJudge judge = new FakeJudge();
                    ctx.Judge = judge;
                    List<CheckResult> r = await new RubricGrader().GradeAsync(ctx, ct).ConfigureAwait(false);
                    GAssert.True(r[0].Status == CheckStatusEnum.Passed && r[0].Judged, "expected judged pass");
                    GAssert.Equal("prompt", judge.Received[0].Context, "judge context");
                })
            }, null, null);
        }

        private static Task<List<CheckResult>> Checker(string name, Dictionary<string, string> args, string response, CancellationToken ct)
        {
            CheckSpec spec = new CheckSpec { Id = "k", Checker = name, Args = args };
            return new CheckerGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("checker", spec), response), ct);
        }
    }
}

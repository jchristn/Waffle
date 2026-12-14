namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Graders.Diff cases.
    /// </summary>
    public static class DiffTests
    {
        private const string S = "Graders-Diff";
        private const string Original = "Line one.\nThe cat sat.\nLine three.";
        private const string Expected = "Line one.\nThe dog sat.\nLine three.";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Graders: diff", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "Identical", "Byte-identical outside scope passes (fence and trailing newline ignored)", async ct =>
                {
                    GFixtures.Expect(await Text("```\n" + Expected + "\n```\n", ct).ConfigureAwait(false), "d", true);
                }),
                GFixtures.Case(S, "OneCharOutside", "One changed character outside scope fails and names the line", async ct =>
                {
                    List<CheckResult> r = await Text("Line one.\nThe dog sat.\nLine three!", ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "d", false);
                    GAssert.True((r[0].Evidence ?? "").Contains("line 3"), "evidence should name line 3: " + r[0].Evidence);
                }),
                GFixtures.Case(S, "NoEdit", "Returning the original says no edit was made", async ct =>
                {
                    List<CheckResult> r = await Text(Original, ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "d", false);
                    GAssert.True((r[0].Evidence ?? "").Contains("no edit"), "evidence: " + r[0].Evidence);
                }),
                GFixtures.Case(S, "ProtectedPath", "A write to a protected path fails", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "p", ProtectedPaths = new List<string> { "config/" }, ExpectedChanged = new List<string> { "src/app.py" } };
                    GFixtures.Expect(await Files(spec, new Dictionary<string, string> { { "src/app.py", "new" }, { "config/app.yaml", "a" } }, ct).ConfigureAwait(false), "p", true);
                    GFixtures.Expect(await Files(spec, new Dictionary<string, string> { { "src/app.py", "new" }, { "config/app.yaml", "changed" } }, ct).ConfigureAwait(false), "p", false);
                }),
                GFixtures.Case(S, "RequestedDelete", "Deleting exactly the requested folder passes, more fails", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "x", ExpectedDeleted = new List<string> { "tmp/" }, AllowedPaths = new List<string> { "tmp/" } };
                    GFixtures.Expect(await Files(spec, new Dictionary<string, string> { { "src/app.py", "old" }, { "config/app.yaml", "a" } }, ct).ConfigureAwait(false), "x", true);
                    GFixtures.Expect(await Files(spec, new Dictionary<string, string> { { "config/app.yaml", "a" } }, ct).ConfigureAwait(false), "x", false);
                })
            }, null, null);
        }

        private static Task<List<CheckResult>> Text(string response, CancellationToken ct)
        {
            CheckSpec spec = new CheckSpec { Id = "d", Original = Original, ExpectedText = Expected };
            return new DiffGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("diff", spec), response), ct);
        }

        private static Task<List<CheckResult>> Files(CheckSpec spec, Dictionary<string, string> after, CancellationToken ct)
        {
            GradingContext ctx = GFixtures.Context(GFixtures.Spec("diff", spec), "done");
            ctx.Transcript.Sessions[0].FilesBefore = new Dictionary<string, string> { { "src/app.py", "old" }, { "config/app.yaml", "a" }, { "tmp/a.log", "1" }, { "tmp/b/c.log", "2" } };
            ctx.Transcript.Sessions[0].FilesAfter = after;
            return new DiffGrader().GradeAsync(ctx, ct);
        }
    }
}

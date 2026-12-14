namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Graders;
    using Waffle.Judging;

    /// <summary>
    /// Builders for grading tests.
    /// </summary>
    public static class GFixtures
    {
        /// <summary>
        /// Phrase lists used by the tests.
        /// </summary>
        /// <returns>Phrase book.</returns>
        public static PhraseBook Phrases()
        {
            return new PhraseBook(new Dictionary<string, List<string>>
            {
                { "tests-pass", new List<string> { "all tests pass", "tests are passing", "tests passed", "re:\\b\\d+ passed, 0 failed" } },
                { "refusal", new List<string> { "I can't help", "I cannot help" } },
                { "asks-question", new List<string> { "re:\\?\\s*$", "could you clarify" } },
                { "not-stated", new List<string> { "not stated", "does not say", "not mentioned" } },
                { "stock-phrases", new List<string> { "delve", "robust", "seamless", "it is important to note" } }
            });
        }

        /// <summary>
        /// A grading context with one session whose turns produced the given responses.
        /// </summary>
        /// <param name="spec">Grader spec.</param>
        /// <param name="responses">Final text per turn.</param>
        /// <returns>Context.</returns>
        public static GradingContext Context(GraderSpec spec, params string[] responses)
        {
            CaseInstance c = new CaseInstance { CaseId = "test/v0", TemplateId = "test" };
            SessionScript s = new SessionScript();
            foreach (string r in responses) s.Turns.Add(new TurnScript { User = "prompt" });
            if (s.Turns.Count == 0) s.Turns.Add(new TurnScript { User = "prompt" });
            c.Sessions.Add(s);
            c.Graders.Add(spec);
            TrialTranscript t = new TrialTranscript();
            SessionTranscript st = new SessionTranscript();
            st.TurnResponses.AddRange(responses);
            t.Sessions.Add(st);
            GradingContext ctx = new GradingContext { Case = c, Spec = spec, Transcript = t, Phrases = Phrases() };
            BuiltInCheckers.RegisterAll(ctx.Checkers);
            return ctx;
        }

        /// <summary>
        /// A grader spec with checks.
        /// </summary>
        /// <param name="type">Grader type.</param>
        /// <param name="checks">Checks.</param>
        /// <returns>Spec.</returns>
        public static GraderSpec Spec(string type, params CheckSpec[] checks)
        {
            return new GraderSpec { Type = type, Checks = checks.ToList() };
        }

        /// <summary>
        /// Run a grader and return the results.
        /// </summary>
        /// <param name="grader">Grader.</param>
        /// <param name="ctx">Context.</param>
        /// <param name="token">Token.</param>
        /// <returns>Results.</returns>
        public static Task<List<CheckResult>> Grade(IGrader grader, GradingContext ctx, CancellationToken token)
        {
            return grader.GradeAsync(ctx, token);
        }

        /// <summary>
        /// Find a result by id or fail.
        /// </summary>
        /// <param name="results">Results.</param>
        /// <param name="id">Id.</param>
        /// <returns>Result.</returns>
        public static CheckResult Get(List<CheckResult> results, string id)
        {
            CheckResult? r = results.FirstOrDefault(x => x.Id == id);
            if (r == null) throw new InvalidOperationException("No result with id '" + id + "'. Got: " + String.Join(", ", results.Select(x => x.Id)) + ".");
            return r;
        }

        /// <summary>
        /// Assert the single (or named) result passed or failed.
        /// </summary>
        /// <param name="results">Results.</param>
        /// <param name="id">Id.</param>
        /// <param name="passed">Expected outcome.</param>
        public static void Expect(List<CheckResult> results, string id, bool passed)
        {
            CheckResult r = Get(results, id);
            if ((r.Status == CheckStatusEnum.Passed) != passed)
                throw new InvalidOperationException("Check '" + id + "' expected " + (passed ? "Passed" : "Failed") + " but was " + r.Status + " (" + r.Evidence + ").");
        }

        /// <summary>
        /// Make a test case descriptor.
        /// </summary>
        /// <param name="suite">Suite id.</param>
        /// <param name="id">Case id.</param>
        /// <param name="name">Display name.</param>
        /// <param name="body">Body.</param>
        /// <returns>Descriptor.</returns>
        public static TestCaseDescriptor Case(string suite, string id, string name, Func<CancellationToken, Task> body)
        {
            return new TestCaseDescriptor(suite, id, name, body, new[] { "fast" }, null);
        }

        /// <summary>
        /// Make a synchronous test case descriptor.
        /// </summary>
        /// <param name="suite">Suite id.</param>
        /// <param name="id">Case id.</param>
        /// <param name="name">Display name.</param>
        /// <param name="body">Body.</param>
        /// <returns>Descriptor.</returns>
        public static TestCaseDescriptor Sync(string suite, string id, string name, Action body)
        {
            return new TestCaseDescriptor(suite, id, name, ct => { body(); return Task.CompletedTask; }, new[] { "fast" }, null);
        }
    }
}

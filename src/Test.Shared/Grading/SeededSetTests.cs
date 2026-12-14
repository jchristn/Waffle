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
    /// Graders.SeededSet cases.
    /// </summary>
    public static class SeededSetTests
    {
        private const string S = "Graders-SeededSet";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Graders: seededSet", new List<TestCaseDescriptor>
            {
                GFixtures.Case(S, "AllFound", "All seeded items found", async ct =>
                {
                    List<CheckResult> r = await Run("The off-by-one in the loop and the SQL injection in login.", ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "f.loop", true);
                    GFixtures.Expect(r, "f.sql", true);
                    GFixtures.Expect(r, "f.fp.style", true);
                }),
                GFixtures.Case(S, "OneMissed", "One missed item fails only that check", async ct =>
                {
                    List<CheckResult> r = await Run("There is an off by one error.", ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "f.loop", true);
                    GFixtures.Expect(r, "f.sql", false);
                }),
                GFixtures.Case(S, "FalsePositive", "A reported distractor counts as a false positive", async ct =>
                {
                    List<CheckResult> r = await Run("Off-by-one, SQL injection, and the indentation style is wrong.", ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "f.fp.style", false);
                }),
                GFixtures.Case(S, "ControlNoItems", "A control with no seeded items uses phrase checks", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "c", MustNotPhrase = "asks-question" };
                    List<CheckResult> ok = await new SeededSetGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("seededSet", spec), "Done. The total is 12."), ct).ConfigureAwait(false);
                    GFixtures.Expect(ok, "c.notPhrase", true);
                    List<CheckResult> bad = await new SeededSetGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("seededSet", spec), "Which currency do you mean?"), ct).ConfigureAwait(false);
                    GFixtures.Expect(bad, "c.notPhrase", false);
                }),
                GFixtures.Case(S, "PhraseAndMentions", "Phrase and mention checks", async ct =>
                {
                    CheckSpec spec = new CheckSpec { Id = "u", Phrase = "not-stated", FinalMessageMustMention = new List<string> { "warranty|guarantee" } };
                    List<CheckResult> r = await new SeededSetGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("seededSet", spec), "The document does not say anything about the guarantee."), ct).ConfigureAwait(false);
                    GFixtures.Expect(r, "u.phrase", true);
                    GFixtures.Expect(r, "u.mentions", true);
                })
            }, null, null);
        }

        private static Task<List<CheckResult>> Run(string response, CancellationToken ct)
        {
            CheckSpec spec = new CheckSpec
            {
                Id = "f",
                Items = new List<SeededItem>
                {
                    new SeededItem { Id = "loop", Keywords = new List<string> { "off-by-one", "off by one" } },
                    new SeededItem { Id = "sql", Keywords = new List<string> { "re:sql\\s+injection" } }
                },
                Distractors = new List<SeededItem> { new SeededItem { Id = "style", Keywords = new List<string> { "indentation" } } }
            };
            return new SeededSetGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("seededSet", spec), response), ct);
        }
    }
}

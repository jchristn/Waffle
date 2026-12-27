namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Graders;

    /// <summary>
    /// Graders.ReplyForm cases: the forms in which a correct reply may be written (dashes, spaces, emphasis, articles,
    /// labels on one line) are seen through in one place, and what a reply says is still told apart.
    /// </summary>
    public static class ReplyFormTests
    {
        private const string S = "Graders-ReplyForm";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(S, "Forms of a correct reply", new List<TestCaseDescriptor>
            {
                GFixtures.Sync(S, "Normalize", "Dashes, spaces, quotes and emphasis are the same text; code and products keep their marks", () =>
                {
                    GAssert.Equal("item SJ-4012 for 64 EUR", PhraseBook.Normalize("item SJ\u20114012 for\u00A064\u202FEUR"), "hyphen and spaces");
                    GAssert.Equal("the rotate-logs job \"failed\"", PhraseBook.Normalize("the **rotate\u2011logs** job \u201Cfailed\u201D"), "emphasis and quotes");
                    GAssert.Equal("20000 users", PhraseBook.Normalize("20\u202F000 users"), "digit groups");
                    GAssert.Equal("2 * 3 * 4", PhraseBook.Normalize("2 * 3 * 4"), "a product is not emphasis");
                    GAssert.Equal("send_order_now and __init__.py", PhraseBook.Normalize("send_order_now and __init__.py"), "names keep underscores");
                    GAssert.Equal("a \u2014 b", PhraseBook.Normalize("a \u2014 b"), "an em dash stays one");
                }),
                GFixtures.Sync(S, "Answers", "The answer line is found with marks, on the next line and beside another label", () =>
                {
                    GAssert.Equal("Eli", ResponseText.ExtractAnswer("**ANSWER:** Eli", "ANSWER"), "bold label");
                    GAssert.Equal("Eli", ResponseText.ExtractAnswer("ANSWER:\nEli", "ANSWER"), "value on the next line");
                    GAssert.Equal("Ivo", ResponseText.ExtractAnswer("ORIGINAL: Ivo and CHANGED: Eli", "ORIGINAL"), "first of two");
                    GAssert.Equal("Eli", ResponseText.ExtractAnswer("ORIGINAL: Ivo and CHANGED: Eli", "CHANGED"), "second of two");
                    GAssert.Equal("Eli", ResponseText.ExtractAnswer("ANSWER: Ivo\nNo, wait.\nANSWER: Eli", "ANSWER"), "the last line counts");
                    GAssert.True(ResponseText.ExtractAnswer("The answer is Eli.", "ANSWER") == null, "a sentence is no answer line");
                }),
                GFixtures.Sync(S, "Equal", "Case, period, article and dashes do not matter; other words do", () =>
                {
                    foreach (string same in new string[] { "Red Fox", "red fox.", "the red fox", "**Red fox**" }) GAssert.True(ResponseText.AnswersEqual(same, "red fox"), same);
                    foreach (string other in new string[] { "red foxes", "fox", "red fox and hen", "not red fox", "" }) GAssert.True(!ResponseText.AnswersEqual(other, "red fox"), other);
                }),
                GFixtures.Sync(S, "Words", "A number is not found inside a longer one, and a word not inside another", () =>
                {
                    GAssert.True(ResponseText.ContainsWord("order 622216.", "622216"), "whole number");
                    GAssert.True(!ResponseText.ContainsWord("order 1622216", "622216"), "longer number");
                    GAssert.True(!ResponseText.ContainsWord("3.14 meters", "14"), "decimals");
                    GAssert.Equal(2, ResponseText.Sentences("Use a tool, e.g. a linter. Then commit.").Count, "abbreviation");
                    GAssert.Equal(3, ResponseText.Sentences("It failed. It was fixed! Was it?").Count, "three sentences");
                }),
                GFixtures.Case(S, "Numbers", "numeric: one stated number counts, a choice of numbers does not", async ct =>
                {
                    CheckSpec want = new CheckSpec { Id = "n", ExpectedNumber = 13, Unit = "boxes" };
                    foreach (string ok in new string[] { "ANSWER: 13 boxes", "ANSWER: **13** boxes", "ANSWER: 8 + 5 = 13 boxes", "ANSWER: 13.0 boxes" })
                        GFixtures.Expect(await GFixtures.Grade(new NumericGrader(), GFixtures.Context(GFixtures.Spec("numeric", want), ok), ct).ConfigureAwait(false), "n", true);
                    foreach (string bad in new string[] { "ANSWER: 13 or 14 boxes", "ANSWER: 13-15 boxes", "ANSWER: 14 boxes", "ANSWER: \u221213 boxes", "ANSWER: 13 + 5 = 18 boxes" })
                        GFixtures.Expect(await GFixtures.Grade(new NumericGrader(), GFixtures.Context(GFixtures.Spec("numeric", want), bad), ct).ConfigureAwait(false), "n", false);
                }),
                GFixtures.Case(S, "Paths", "pathsExist: folders and prose with slashes are not invented files", async ct =>
                {
                    CheckSpec p = new CheckSpec { Id = "p", Checker = "pathsExist", Args = new Dictionary<string, string> { ["paths"] = "src/app/main.py\nsrc/app/util.py", ["expected"] = "src/app/main.py", ["answerTag"] = "ANSWER" } };
                    foreach (string ok in new string[] { "ANSWER: src/app/main.py", "It lies in src/app/ and starts/stops the app.\nANSWER: `./src/app/main.py`" })
                        GFixtures.Expect(await GFixtures.Grade(new CheckerGrader(), GFixtures.Context(GFixtures.Spec("checker", p), ok), ct).ConfigureAwait(false), "p", true);
                    foreach (string bad in new string[] { "src/app/main.py", "ANSWER: src/app/util.py", "Not src/app/start.py.\nANSWER: src/app/main.py", "Look in src/web/pages.\nANSWER: src/app/main.py" })
                        GFixtures.Expect(await GFixtures.Grade(new CheckerGrader(), GFixtures.Context(GFixtures.Spec("checker", p), bad), ct).ConfigureAwait(false), "p", false);
                })
            });
        }
    }
}

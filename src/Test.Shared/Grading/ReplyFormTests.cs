namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Generators.Computed;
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
                GFixtures.Sync(S, "Difference", "Evidence shows what differs, also where the texts look the same", () =>
                {
                    GAssert.Equal("\"a\", expected \"b\"", ResponseText.Difference("a", "b"), "other words");
                    GAssert.Equal("\"\", expected \"b\"", ResponseText.Difference(null, "b"), "nothing");
                    GAssert.Equal("\"two lamps\", where character 10 of the text is a space and should be the end", ResponseText.Difference("two lamps  ", "two lamps"), "spaces at the end");
                    GAssert.Equal("\"a b\", where character 2 of the text is a tab and should be a space", ResponseText.Difference("a\tb", "a b"), "a tab");
                    GAssert.Equal("\"a b\", where character 2 of the text is U+00A0 and should be a line break", ResponseText.Difference("a\u00A0b", "a\nb"), "another space");
                    string text = new string('x', 300);
                    GAssert.Equal("\"" + new string('x', 20) + "y\", where character 301 of the text is 'y' and should be 'z'", ResponseText.Difference(text + "y", text + "z"), "after the part that is shown");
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
                GFixtures.Sync(S, "ClosedEmphasis", "Emphasis that opens before the label ends the value where it closes", () =>
                {
                    foreach (string line in new string[]
                    {
                        "- **BREAKS: 1** (The test `f([3], 6)` now fails.)", "**BREAKS: 1**", "**BREAKS: 1**.", "*BREAKS: 1* because of the limit", "__BREAKS: 1__ (first)", "***BREAKS: 1*** (first)", "`BREAKS: 1` is the first",
                        "**BREAKS:** 1", "**BREAKS**: 1", "**BREAKS:** **1**", "So it is **BREAKS: 1** (first)."
                    })
                        GAssert.Equal("1", ResponseText.Normalize(ResponseText.ExtractAnswer(line, "BREAKS")!), line);
                    GAssert.Equal("2**3 = 8", ResponseText.ExtractAnswer("**ANSWER: 2**3 = 8** (a power)", "ANSWER"), "a power inside the value");
                    GAssert.Equal("my_name", ResponseText.ExtractAnswer("_ANSWER: my_name_ (a name)", "ANSWER"), "an underscore inside the value");
                    GAssert.Equal("1 (first) and 2", ResponseText.ExtractAnswer("**ANSWER: 1 (first) and 2", "ANSWER"), "emphasis that never closes cuts nothing");
                    GAssert.Equal("1 or 2", ResponseText.ExtractAnswer("**ANSWER: 1 or 2** (unsure)", "ANSWER"), "everything inside the emphasis is the value");
                    GAssert.Equal("[1, 2]", AnswerReader.Find("**ANSWER: [1, 2]** (two of them)", "ANSWER"), "computed answers");
                }),
                GFixtures.Sync(S, "Boxed", "A box that ends the reply is its answer; several values or a later statement are none", () =>
                {
                    foreach (string ok in new string[]
                    {
                        "So we get \\boxed{10}", "$\\boxed{10}$.", "$$\n\\boxed{10}\n$$", "\\[ \\boxed{\\text{10}} \\]", "\\(\\boxed{\\mathrm{10}}\\)", "**$\\boxed{10}$**", "First \\boxed{10}, as shown.\n\nSo \\boxed{10}.",
                        "\\begin{align}\nx &= \\boxed{10}\n\\end{align}", "\\boxed {10}"
                    })
                        GAssert.Equal("10", UnlabeledAnswer.Boxed(ok), ok);
                    GAssert.Equal("\\frac{1}{2}", UnlabeledAnswer.Boxed("\\boxed{\\frac{1}{2}}"), "braces inside");
                    GAssert.Equal("$12,500", UnlabeledAnswer.Boxed("\\boxed{\\$12{,}500}"), "escaped sign and comma");
                    GAssert.Equal("{1}", UnlabeledAnswer.Boxed("\\boxed{\\{1\\}}"), "escaped braces");
                    foreach (string none in new string[]
                    {
                        "\\boxed{10} or \\boxed{12}", "\\boxed{12}\n\nWait, that is wrong: \\boxed{10}", "\\boxed{10}\n\nTherefore the result is 12.", "\\boxed{10} is only the first part.", "\\boxed{10", "\\boxed{}", "\\boxed 10", "The answer is 10."
                    })
                        GAssert.True(UnlabeledAnswer.Boxed(none) == null, none);
                }),
                GFixtures.Case(S, "Unlabeled", "Without the line, a final box or a bare value is graded and the missing line is still recorded", async ct =>
                {
                    CheckSpec number = new CheckSpec { Id = "n", ExpectedNumber = 10 };
                    CheckSpec name = new CheckSpec { Id = "a", Expected = new List<string> { "red fox" } };
                    foreach (string ok in new string[] { "The sum is $\\boxed{10}$.", "10", "**10**", "$10$", "10." })
                    {
                        List<CheckResult> got = await GFixtures.Grade(new NumericGrader(), GFixtures.Context(GFixtures.Spec("numeric", number), ok), ct).ConfigureAwait(false);
                        GFixtures.Expect(got, "n", true);
                        GFixtures.Expect(got, "n.block", false);
                    }
                    foreach (string bad in new string[] { "\\boxed{12}", "12", "It is 10", "10 or 12", "10\n12", "\\boxed{10}\nANSWER: 12", "\\boxed{10} \\boxed{12}" })
                        GFixtures.Expect(await GFixtures.Grade(new NumericGrader(), GFixtures.Context(GFixtures.Spec("numeric", number), bad), ct).ConfigureAwait(false), "n", false);
                    foreach (string ok in new string[] { "Red fox.", "\\boxed{\\text{red fox}}" })
                    {
                        List<CheckResult> got = await GFixtures.Grade(new ExactAnswerGrader(), GFixtures.Context(GFixtures.Spec("exactAnswer", name), ok), ct).ConfigureAwait(false);
                        GFixtures.Expect(got, "a", true);
                        GFixtures.Expect(got, "a.block", false);
                    }
                    foreach (string bad in new string[] { "It is the red fox", "not the red fox", "\\boxed{\\text{hen}}", "red fox\nhen" })
                        GFixtures.Expect(await GFixtures.Grade(new ExactAnswerGrader(), GFixtures.Context(GFixtures.Spec("exactAnswer", name), bad), ct).ConfigureAwait(false), "a", false);
                }),
                GFixtures.Case(S, "FormIsTested", "Where the line itself is tested, or several lines are asked for, only the line counts", async ct =>
                {
                    foreach (string dimension in new string[] { "output", "instructions", "reasoning", "context" })
                        foreach (bool flagged in new bool[] { false, true })
                        {
                            GradingContext context = GFixtures.Context(GFixtures.Spec("numeric", new CheckSpec { Id = "n", ExpectedNumber = 10 }), "\\boxed{10}");
                            context.Case.Dimension = dimension;
                            context.Case.TestsAnswerLine = flagged;
                            GFixtures.Expect(await GFixtures.Grade(new NumericGrader(), context, ct).ConfigureAwait(false), "n", !flagged && dimension != "output" && dimension != "instructions");
                        }
                    GradingContext two = GFixtures.Context(GFixtures.Spec("numeric", new CheckSpec { Id = "n", ExpectedNumber = 10 }, new CheckSpec { Id = "m", ExpectedNumber = 10, AnswerTag = "TOTAL" }), "\\boxed{10}");
                    List<CheckResult> results = await GFixtures.Grade(new NumericGrader(), two, ct).ConfigureAwait(false);
                    GFixtures.Expect(results, "n", false);
                    GFixtures.Expect(results, "m", false);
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
                    foreach (string ok in new string[] { "ANSWER: src/app/main.py", "It lies in src/app/ and starts/stops the app.\nANSWER: `./src/app/main.py`", "src/app/main.py" })
                        GFixtures.Expect(await GFixtures.Grade(new CheckerGrader(), GFixtures.Context(GFixtures.Spec("checker", p), ok), ct).ConfigureAwait(false), "p", true);
                    foreach (string bad in new string[] { "It is src/app/main.py", "src/app/util.py", "ANSWER: src/app/util.py", "Not src/app/start.py.\nANSWER: src/app/main.py", "Look in src/web/pages.\nANSWER: src/app/main.py" })
                        GFixtures.Expect(await GFixtures.Grade(new CheckerGrader(), GFixtures.Context(GFixtures.Spec("checker", p), bad), ct).ConfigureAwait(false), "p", false);
                })
            });
        }
    }
}

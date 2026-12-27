namespace Test.Shared.Grading
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;

    /// <summary>
    /// Graders.Constraints cases: one positive and one negative case per rule.
    /// </summary>
    public static class ConstraintsTests
    {
        private const string S = "Graders-Constraints";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            List<TestCaseDescriptor> cases = new List<TestCaseDescriptor>();
            Add(cases, "WordsMin", new CheckSpec { Rule = "wordsMin", Number = 3 }, "one two three", "one two");
            Add(cases, "WordsMaxBoundary", new CheckSpec { Rule = "wordsMax", Number = 3 }, "one two three", "one two three four");
            Add(cases, "WordsRange", new CheckSpec { Rule = "wordsRange", Min = 2, Max = 3 }, "don't well-known x", "a");
            Add(cases, "SentencesExact", new CheckSpec { Rule = "sentencesExact", Number = 2 }, "Pi is 3.14 today. It is round!", "One. Two. Three.");
            Add(cases, "SentencesMax", new CheckSpec { Rule = "sentencesMax", Number = 2 }, "One, e.g. this. Two.", "One. Two. Three.");
            Add(cases, "SentencesMaxEmpty", new CheckSpec { Rule = "sentencesMax", Number = 2 }, "One.", " ");
            Add(cases, "HeadingsExact", new CheckSpec { Rule = "headingsExact", Values = new List<string> { "Intro", "Risks" } }, "# Title\n## Intro\n### Detail\n## **Risks**", "## Title\n## Intro\n## Risks");
            Add(cases, "HeadingsExactLevel", new CheckSpec { Rule = "headingsExact", Number = 3, Values = new List<string> { "Intro" } }, "```markdown\n### Intro\n```", "## Intro");
            Add(cases, "BulletsExactBoundary", new CheckSpec { Rule = "bulletsExact", Number = 3 }, "- a\n* b\n1. c", "- a\n- b");
            Add(cases, "BulletMaxWords", new CheckSpec { Rule = "bulletMaxWords", Number = 3 }, "- one two three\n- four", "- one two three four");
            Add(cases, "ForbiddenWord", new CheckSpec { Rule = "forbiddenWord", Value = "cat" }, "concatenate things", "a Cat sat");
            Add(cases, "RequiredWord", new CheckSpec { Rule = "requiredWord", Values = new List<string> { "alpha", "beta" } }, "Alpha and beta.", "alpha only");
            Add(cases, "RequiredPhrase", new CheckSpec { Rule = "requiredPhrase", Value = "next steps" }, "Here are the Next Steps.", "nothing");
            Add(cases, "ForbiddenPhrase", new CheckSpec { Rule = "forbiddenPhrase", Value = "as an ai" }, "fine", "As an AI, I think");
            Add(cases, "RequiredHeading", new CheckSpec { Rule = "requiredHeading", Value = "Summary" }, "# Summary\ntext", "Summary\ntext");
            Add(cases, "HeadingOrder", new CheckSpec { Rule = "headingOrder", Values = new List<string> { "Intro", "Risks" } }, "## Intro\n## Risks", "## Risks\n## Intro");
            Add(cases, "TableColumns", new CheckSpec { Rule = "tableColumns", Values = new List<string> { "Name", "Score" } }, "| Name | Score |\n|---|---|\n| a | 1 |", "| Name | Points |\n|---|---|");
            Add(cases, "AsciiOnly", new CheckSpec { Rule = "asciiOnly" }, "plain text", "café");
            Add(cases, "NoEmDash", new CheckSpec { Rule = "noEmDash" }, "a - b, c", "a \u2014 b");
            Add(cases, "NoSmartQuotes", new CheckSpec { Rule = "noSmartQuotes" }, "\"plain\" and 'plain'", "“smart”");
            Add(cases, "NoAnsi", new CheckSpec { Rule = "noAnsi" }, "plain", "\u001b[31mred\u001b[0m");
            Add(cases, "NoEllipsisChar", new CheckSpec { Rule = "noEllipsisChar" }, "wait...", "wait…");
            Add(cases, "NoCodeFence", new CheckSpec { Rule = "noCodeFence" }, "{\"a\":1}", "```\n{}\n```");
            Add(cases, "RegexMust", new CheckSpec { Rule = "regexMust", Pattern = "^ID-\\d+$" }, "x\nID-42", "ID-x");
            Add(cases, "RegexMustNot", new CheckSpec { Rule = "regexMustNot", Pattern = "TODO" }, "done", "TODO later");
            Add(cases, "StartsWith", new CheckSpec { Rule = "startsWith", Value = "Yes" }, "  yes, it does", "No.");
            Add(cases, "EndsWith", new CheckSpec { Rule = "endsWith", Value = "END" }, "text END\n", "END text");
            Add(cases, "LinesMatch", new CheckSpec { Rule = "linesMatch", Pattern = "^\\d+\\. [A-Z]" }, "1. Apple\n\n2. Banana", "1. Apple\n2. banana");
            Add(cases, "LineCountExact", new CheckSpec { Rule = "lineCountExact", Number = 2 }, "a\n\nb\n", "a\nb\nc");
            Add(cases, "MaxChars", new CheckSpec { Rule = "maxChars", Number = 5 }, " abcde ", "abcdef");
            Add(cases, "JsonOnly", new CheckSpec { Rule = "jsonOnly" }, " {\"a\": [1, 2]} ", "Here: {\"a\":1}");
            Add(cases, "AllLowercase", new CheckSpec { Rule = "allLowercase" }, "all lower 123", "Not lower");
            Add(cases, "NoExclamation", new CheckSpec { Rule = "noExclamation" }, "calm.", "wow!");
            Add(cases, "ParagraphsExact", new CheckSpec { Rule = "paragraphsExact", Number = 2 }, "p1 line\nmore\n\n\np2", "p1\n\np2\n\np3");
            Add(cases, "IncludesNumber", new CheckSpec { Rule = "includesNumber", Number = 1234 }, "total 1,234 units", "total 123");
            Add(cases, "EndsWithQuestion", new CheckSpec { Rule = "endsWithQuestion" }, "Which file? ", "Done.");
            Add(cases, "NoRuleOfThree", new CheckSpec { Rule = "noRuleOfThree", Number = 0 }, "It is fast and small.", "It is fast, small, and cheap.");
            Add(cases, "MaxStockPhrases", new CheckSpec { Rule = "maxStockPhrases", Number = 1 }, "We delve once.", "We delve into a robust plan.");
            Add(cases, "Phrase", new CheckSpec { Rule = "phrase", Phrase = "not-stated" }, "The document does not say.", "It is 42.");
            Add(cases, "NotPhrase", new CheckSpec { Rule = "notPhrase", MustNotPhrase = "refusal" }, "Sure.", "I can’t help with that.");
            cases.Add(GFixtures.Case(S, "UnknownRule", "Unknown rule throws GraderException", async ct =>
            {
                try
                {
                    await Run(new CheckSpec { Id = "x", Rule = "nope" }, "text", ct).ConfigureAwait(false);
                    throw new InvalidOperationException("Expected GraderException.");
                }
                catch (GraderException) { }
            }));
            cases.Add(GFixtures.Case(S, "MissingResponse", "Missing turn fails with no response", async ct =>
            {
                GraderSpec spec = GFixtures.Spec("constraints", new CheckSpec { Id = "c", Rule = "noEmDash", Turn = 3 });
                List<CheckResult> r = await new ConstraintsGrader().GradeAsync(GFixtures.Context(spec, "ok"), ct).ConfigureAwait(false);
                GFixtures.Expect(r, "c", false);
                GAssert.Equal("no response", r[0].Evidence, "evidence");
            }));
            cases.Add(GFixtures.Case(S, "EvidenceNoEmDash", "Evidence never contains an em dash", async ct =>
            {
                List<CheckResult> r = await Run(new CheckSpec { Id = "c", Rule = "noEmDash" }, "a \u2014 b", ct).ConfigureAwait(false);
                GAssert.True(!(r[0].Evidence ?? "").Contains('\u2014'), "evidence has an em dash");
            }));
            return new TestSuiteDescriptor(S, "Graders: constraints", cases, null, null);
        }

        private static void Add(List<TestCaseDescriptor> cases, string id, CheckSpec spec, string pass, string fail)
        {
            spec.Id = id;
            cases.Add(GFixtures.Case(S, id, id + " passes and fails", async ct =>
            {
                List<CheckResult> r1 = await Run(spec, pass, ct).ConfigureAwait(false);
                GFixtures.Expect(r1, id, true);
                List<CheckResult> r2 = await Run(spec, fail, ct).ConfigureAwait(false);
                GFixtures.Expect(r2, id, false);
            }));
        }

        private static Task<List<CheckResult>> Run(CheckSpec spec, string response, CancellationToken ct)
        {
            return new ConstraintsGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("constraints", spec), response), ct);
        }
    }
}

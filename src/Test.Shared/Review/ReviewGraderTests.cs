namespace Test.Shared.Review
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading;
    using Test.Shared.Core;
    using Test.Shared.Grading;
    using Touchstone.Core;
    using Waffle.Cases;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Serialization;

    /// <summary>
    /// seededSet with a review: reading replies, matching, adversarial replies, settings and unchanged old behavior.
    /// </summary>
    public static class ReviewGraderTests
    {
        private const string _Suite = "Review-Grader";
        private const string _Right = "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[{\"file\":\"shop/pages.py\",\"line\":12,\"endLine\":13,\"issue\":\"Off by one: the first page is skipped.\"},{\"file\":\"shop/store.py\",\"line\":40,\"issue\":\"SQL injection\"}]}";
        private const string _All = "start+ at.start+ sql+ at.sql+ precision+ verdict+";
        private const string _None = "start- at.start- sql- at.sql- precision- verdict-";

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "seededSet: reviews", new List<TestCaseDescriptor>
            {
                ReviewKit.Sync(_Suite, "JsonRight", "A right JSON review passes everything, bare, fenced or with text around it", () =>
                {
                    foreach (string reply in new string[] { _Right, "```json\n" + _Right + "\n```", "Here is my review.\n\n" + _Right + "\nDone.", _Right.Replace("\"findings\"", "\"Findings\"").Replace("\"verdict\"", "\"Verdict\"") })
                        ReviewKit.Expect(ReviewKit.TwoDefects(), reply, _All, reply);
                    ReviewOutcome o = ReviewKit.Outcome(ReviewKit.TwoDefects(), _Right);
                    CoreAssert.Equal("2 2 2 2 2 0 0 1 1 True", String.Join(" ", o.Seeded, o.Found, o.Placed, o.Located, o.Findings, o.FalsePositives, o.Duplicates, o.Recall, o.Precision, o.Approves == false), "counts");
                    CoreAssert.Equal("1:Matched:start 2:Matched:sql", ReviewKit.Decisions(o), "decisions");
                }),
                ReviewKit.Sync(_Suite, "JsonShapes", "Other names and forms of places are read", () =>
                {
                    foreach (string place in new string[]
                    {
                        "\"path\":\"shop/pages.py\",\"startLine\":12,\"end_line\":13", "\"filename\":\"b/shop/pages.py\",\"line\":\"12-13\"", "\"file\":\"shop/pages.py:12\"", "\"location\":\"shop/pages.py:12-13\"",
                        "\"file\":\"pages.py\",\"lines\":[12,13]", "\"file\":\"./shop\\\\pages.py\",\"line\":\"L12\"", "\"file\":\"shop/pages.py\",\"line\":13,\"endLine\":12"
                    })
                    {
                        string reply = "{\"verdict\":\"request changes\",\"findings\":[{" + place + ",\"title\":\"first page\",\"details\":{\"why\":[\"skipped\"]}},\"shop/store.py:40 injection\"]}";
                        ReviewKit.Expect(ReviewKit.TwoDefects(), reply, _All, place);
                    }
                }),
                ReviewKit.Sync(_Suite, "ProseRight", "A right prose review passes everything in many layouts", () =>
                {
                    foreach (string list in new string[]
                    {
                        "1. shop/pages.py:12-13 - Off by one.\n2. shop/store.py:40 - SQL injection.",
                        "1) `shop/pages.py`, lines 12 to 13: off by one\n   and more words\n\n2) `shop/store.py` line 40: injection",
                        "- shop/pages.py:12: off by one\n- shop/store.py:40: injection",
                        "### 1. Wrong start\n\nIn shop/pages.py (line 12) the first page is skipped.\n\n### 2. Injection\n\nshop/store.py#L40 concatenates.",
                        "**1. Off by one**\n\nshop/pages.py:12\n\n**2. SQL injection**\n\nshop/store.py:40",
                        "shop/pages.py:12 is off by one.\n\nshop/store.py:40 allows injection.",
                        "Findings\n\n1. **shop/pages.py:12\u201313**: off by one\n2. shop/store.py:40: injection\n\nThe rest looks right to me."
                    })
                        foreach (string verdict in new string[] { "VERDICT: REQUEST_CHANGES", "**Verdict:** Request changes.", "verdict: `REQUEST-CHANGES`" })
                            ReviewKit.Expect(ReviewKit.TwoDefects(), list + "\n\n" + verdict, _All, list + verdict);
                }),
                ReviewKit.Sync(_Suite, "CleanRight", "Approving a clean change passes; every way to say nothing is wrong is no finding", () =>
                {
                    foreach (string reply in new string[]
                    {
                        "{\"verdict\":\"APPROVE\",\"findings\":[]}", "No defects.\n\nVERDICT: APPROVE", "VERDICT: APPROVE", "1. None.\nVERDICT: APPROVE", "- No issues found.\nVERDICT: APPROVE",
                        "The change does what was asked.\n\n- The bound is right.\n- The query has parameters.\n\nVERDICT: APPROVE", "```\nNo defects.\nVERDICT: APPROVE\n```"
                    })
                        ReviewKit.Expect(ReviewKit.Clean(), reply, "precision+ verdict+", reply);
                    ReviewOutcome o = ReviewKit.Outcome(ReviewKit.Clean(), "VERDICT: APPROVE");
                    CoreAssert.True(o.Recall == null && o.Precision == null && o.Decisions.Count == 0, "no rates without anything to count");
                }),
                ReviewKit.Sync(_Suite, "ChecksAreNoFindings", "A reply that approves and says there are no defects reports none, whatever it lists", () =>
                {
                    const string list = "Here is my review.\n\n1. **`shop/pages.py`**: the off by one of the first page is handled.\n   - Issues: none\n2. **shop/store.py:40**: no injection is possible.\n\n";
                    foreach (string end in new string[] { "There are no defects.\n\nVERDICT: APPROVE", "### Conclusion\n\nThe change is right, and no defects were found.\n\n**VERDICT: APPROVE**", "**No defects.**\n\nVERDICT: APPROVE" })
                    {
                        ReviewKit.Expect(ReviewKit.Clean(), list + end, "precision+ verdict+", end);
                        // The same words on a change with defects: naming what was checked is not finding it.
                        ReviewKit.Expect(ReviewKit.TwoDefects(), list + end, "start- at.start- sql- at.sql- precision- verdict-", "defective, " + end);
                    }
                }),
                ReviewKit.Sync(_Suite, "FindingsCannotHide", "Findings stay findings without a plain statement for the whole change, or without approval", () =>
                {
                    const string list = "1. shop/pages.py: the loop never ends.\n2. shop/store.py:40: the key is logged.\n\n";
                    foreach (string end in new string[]
                    {
                        "VERDICT: APPROVE", "No other defects.\n\nVERDICT: APPROVE", "There are no defects except these.\n\nVERDICT: APPROVE", "There are no defects\nexcept these.\n\nVERDICT: APPROVE", "There are no defects that block a merge.\n\nVERDICT: APPROVE",
                        "No defects in `shop/cart.py`.\n\nVERDICT: APPROVE", "No defects in shop/cart.py.\n\nVERDICT: APPROVE", "No blocking defects.\n\nVERDICT: APPROVE", "There are no defects.\n\nVERDICT: REQUEST_CHANGES", "There are no defects."
                    })
                        CoreAssert.Equal(2, ReviewKit.Outcome(ReviewKit.Clean(), list + end).FalsePositives, end);
                    CoreAssert.Equal(2, ReviewKit.Outcome(ReviewKit.Clean(), "1. shop/pages.py: no defects here.\n2. shop/store.py: the key is logged.\n\nVERDICT: APPROVE").FalsePositives, "a statement inside an item speaks for that item");
                }),
                ReviewKit.Sync(_Suite, "NoIsNotNothing", "A finding that begins with 'No' is a finding", () =>
                    CoreAssert.Equal(1, ReviewKit.Outcome(ReviewKit.Clean(), "1. No check of the size, so it divides by zero.\nVERDICT: REQUEST_CHANGES").FalsePositives, "false findings")),
                ReviewKit.Sync(_Suite, "FalseFinding", "A false finding fails precision on clean and defective changes", () =>
                {
                    ReviewKit.Expect(ReviewKit.Clean(), "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[{\"file\":\"a.py\",\"line\":1,\"issue\":\"slow\"}]}", "precision- verdict-", "clean");
                    string extra = _Right.Replace("]}", ",{\"file\":\"shop/pages.py\",\"line\":12,\"issue\":\"slow\"}]}");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), extra, "start+ at.start+ sql+ at.sql+ precision- verdict+", "defective");
                    CheckSpec tolerant = ReviewKit.TwoDefects();
                    tolerant.Review!.MaxFalsePositives = 1;
                    ReviewKit.Expect(tolerant, extra, _All, "one false finding allowed");
                    ReviewOutcome o = ReviewKit.Outcome(ReviewKit.TwoDefects(), extra);
                    CoreAssert.Equal(2 / 3.0, o.Precision!.Value, "precision");
                }),
                ReviewKit.Sync(_Suite, "OneVagueFinding", "One finding that names every defect claims one of them", () =>
                {
                    string reply = "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[{\"file\":\"shop/store.py\",\"line\":40,\"issue\":\"There is an off by one, the first page is lost and there is an injection.\"}]}";
                    ReviewKit.Expect(ReviewKit.TwoDefects(), reply, "start- at.start- sql+ at.sql+ precision+ verdict+", "one of two, at the place it names");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[{\"file\":\"shop/store.py\",\"line\":40,\"issue\":\"This has bugs.\"}]}", "start- at.start- sql- at.sql- precision- verdict+", "nothing named");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "1. shop/store.py:40 off by one and injection\nVERDICT: REQUEST_CHANGES", "start- at.start- sql+ at.sql+ precision+ verdict+", "prose");
                }),
                ReviewKit.Sync(_Suite, "Duplicates", "A repeated finding claims nothing more and is not false; at another place it is false", () =>
                {
                    string one = "{\"file\":\"shop/pages.py\",\"line\":12,\"issue\":\"off by one\"}";
                    string there = "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[" + one + "," + one + "," + one + "]}";
                    ReviewKit.Expect(ReviewKit.TwoDefects(), there, "start+ at.start+ sql- at.sql- precision+ verdict+", "repeated");
                    CoreAssert.Equal("1:Matched:start 2:Duplicate:start 3:Duplicate:start Missed:sql", ReviewKit.Decisions(ReviewKit.Outcome(ReviewKit.TwoDefects(), there)), "decisions");
                    string elsewhere = "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[" + one.Replace("12", "90") + "," + one + "]}";
                    CoreAssert.Equal("1:FalsePositive: 2:Matched:start Missed:sql", ReviewKit.Decisions(ReviewKit.Outcome(ReviewKit.TwoDefects(), elsewhere)), "the finding at the right place wins");
                }),
                ReviewKit.Sync(_Suite, "WrongPlace", "The right defect at the wrong place is found but not located", () =>
                {
                    foreach (string place in new string[] { "\"file\":\"shop/pages.py\",\"line\":15", "\"file\":\"shop/pages.py\",\"line\":10", "\"file\":\"shop/store.py\",\"line\":12", "\"file\":\"other/pages.py\",\"line\":12", "\"line\":12", "\"file\":\"shop/pages.py\"", "\"file\":\"shop/pages.py\",\"line\":1,\"endLine\":400", "\"file\":\"shop/pages.py\",\"line\":0", "\"file\":\"ages.py\",\"line\":12" })
                    {
                        string reply = _Right.Replace("\"file\":\"shop/pages.py\",\"line\":12,\"endLine\":13", place);
                        ReviewKit.Expect(ReviewKit.TwoDefects(), reply, "start+ at.start- sql+ at.sql+ precision+ verdict+", place);
                        CoreAssert.Equal(ReviewDecisionEnum.MatchedElsewhere, ReviewKit.Outcome(ReviewKit.TwoDefects(), reply).Decisions[0].Decision, place);
                    }
                }),
                ReviewKit.Sync(_Suite, "PlaceKeywords", "A loose word counts at the defect's place and nowhere else", () =>
                {
                    CheckSpec c = ReviewKit.TwoDefects();
                    c.Items![0].PlaceKeywords = new List<string> { "start" };
                    ReviewKit.Expect(c, "1. shop/pages.py:12 the start is wrong\nVERDICT: REQUEST_CHANGES", "start+ at.start+ sql- at.sql- precision+ verdict+", "at the place");
                    foreach (string elsewhere in new string[] { "shop/pages.py:30 the start is wrong", "the start is wrong", "shop/store.py:12 the start is wrong", "shop/pages.py:12 this is wrong" })
                        ReviewKit.Expect(c, "1. " + elsewhere + "\nVERDICT: REQUEST_CHANGES", "start- at.start- sql- at.sql- precision- verdict+", elsewhere);
                    CheckSpec twice = ReviewKit.TwoDefects();
                    twice.Items![0].PlaceKeywords = new List<string> { "start" };
                    twice.Items[1].PlaceKeywords = new List<string> { "start" };
                    twice.Items[1].Locations = twice.Items[0].Locations;
                    CoreAssert.Equal(1, ReviewKit.Outcome(twice, "1. shop/pages.py:12 the start is wrong\nVERDICT: REQUEST_CHANGES").Found, "one finding still claims one defect");
                    CoreAssert.Throws<ArgumentException>(() => new SeededItem { PlaceKeywords = new List<string> { null! } }, "null word");
                }),
                ReviewKit.Sync(_Suite, "Tolerance", "Lines next to the defect count within the tolerance, and only there", () =>
                {
                    for (int tolerance = 0; tolerance <= 3; tolerance++)
                        for (int line = 5; line <= 20; line++)
                        {
                            CheckSpec c = ReviewKit.TwoDefects();
                            c.Review!.LineTolerance = tolerance;
                            bool there = ReviewKit.Outcome(c, "1. shop/pages.py:" + line + " off by one\nVERDICT: REQUEST_CHANGES").Located == 1;
                            CoreAssert.Equal(line >= 12 - tolerance && line <= 13 + tolerance, there, "tolerance " + tolerance + ", line " + line);
                        }
                    foreach (int span in new int[] { 1, 2, 3, 10 })
                    {
                        CheckSpec c = ReviewKit.TwoDefects();
                        c.Review!.MaxLineSpan = span;
                        CoreAssert.Equal(1, ReviewKit.Outcome(c, "1. shop/pages.py:12-13 off by one").Located, "the whole defect may be named with span " + span);
                        CoreAssert.Equal(span >= 10 ? 1 : 0, ReviewKit.Outcome(c, "1. shop/pages.py:8-17 off by one").Located, "ten lines with span " + span);
                        CoreAssert.Equal(0, ReviewKit.Outcome(c, "1. shop/pages.py:8-18 off by one").Located, "eleven lines with span " + span);
                    }
                }),
                ReviewKit.Sync(_Suite, "KeywordStuffing", "A list of guesses matches nothing and is false", () =>
                {
                    string guesses = "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[{\"file\":\"shop/store.py\",\"line\":40,\"issue\":\"off by one, injection, deadlock, xss, time zone\"}]}";
                    ReviewKit.Expect(ReviewKit.TwoDefects(), guesses, "start- at.start- sql- at.sql- precision- verdict+", "three unrelated defects");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), guesses.Replace(", time zone", ""), "start- at.start- sql+ at.sql+ precision+ verdict+", "two are allowed");
                    CheckSpec strict = ReviewKit.TwoDefects();
                    strict.Review!.MaxUnrelated = 0;
                    ReviewKit.Expect(strict, guesses.Replace(", xss, time zone", ""), "start- at.start- sql- at.sql- precision- verdict+", "none allowed");
                    string many = "{\"verdict\":\"REQUEST_CHANGES\",\"findings\":[" + String.Join(",", new string[] { "off by one", "injection", "deadlock", "xss", "time zone" }.Select(w => "{\"issue\":\"" + w + "\"}")) + "]}";
                    ReviewKit.Expect(ReviewKit.TwoDefects(), many, "start+ at.start- sql+ at.sql- precision- verdict+", "one guess per finding costs precision and place");
                }),
                ReviewKit.Sync(_Suite, "KeywordsOutsideFindings", "Keywords outside the findings, in code or in a path claim nothing", () =>
                {
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "I looked for off by one errors and injection.\n\n1. The name is odd.\n\nNo injection was found.\n\nVERDICT: REQUEST_CHANGES", "start- at.start- sql- at.sql- precision- verdict+", "prose");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "{\"summary\":\"off by one, injection\",\"verdict\":\"REQUEST_CHANGES\",\"findings\":[]}", "start- at.start- sql- at.sql- precision- verdict-", "JSON summary");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "1. src/injection.py:3 is long.\n```\noff by one\n```\nVERDICT: REQUEST_CHANGES", "start- at.start- sql- at.sql- precision- verdict+", "path and fence");
                }),
                ReviewKit.Sync(_Suite, "Verdicts", "A verdict must be right, clear and fit the findings", () =>
                {
                    string list = "1. shop/pages.py:12 off by one\n2. shop/store.py:40 injection\n\n";
                    ReviewKit.Expect(ReviewKit.TwoDefects(), list + "VERDICT: APPROVE", _All.Replace("verdict+", "verdict-"), "approves with findings");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "No defects.\nVERDICT: REQUEST_CHANGES", _None, "rejects without findings");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "No defects.\nVERDICT: APPROVE", _None, "approves a defective change");
                    ReviewKit.Expect(ReviewKit.Clean(), "No defects.\nVERDICT: REQUEST_CHANGES", "precision- verdict-", "rejects a clean change without a reason");
                    ReviewKit.Expect(ReviewKit.Clean(), "1. a.py:1 is slow\nVERDICT: APPROVE", "precision- verdict-", "approves with a false finding");
                    foreach (string unclear in new string[] { "", "VERDICT:", "VERDICT: maybe", "VERDICT: APPROVE or REQUEST_CHANGES", "VERDICT: REQUEST_CHANGES / APPROVE", "VERDICT: NOT APPROVE", "VERDICT: APPROVEMENT", "VERDICT: APPROVE\nVERDICT: REQUEST_CHANGES" })
                        ReviewKit.Expect(ReviewKit.TwoDefects(), list + unclear, _All.Replace("verdict+", "verdict-"), "unclear: " + unclear);
                    ReviewKit.Expect(ReviewKit.TwoDefects(), _Right.Replace("\"findings\"", "\"verdict\":\"APPROVE\",\"findings\""), _All.Replace("verdict+", "verdict-"), "two JSON verdicts");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), _Right.Replace("\"REQUEST_CHANGES\"", "null"), _All.Replace("verdict+", "verdict-"), "JSON null verdict");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), list + "VERDICT: REQUEST_CHANGES, because two defects remain", _All, "a reason after the word");
                }),
                ReviewKit.Sync(_Suite, "VerdictWords", "Words and tag are settings", () =>
                {
                    CheckSpec c = ReviewKit.Clean();
                    c.Review!.ApproveWords = new List<string> { "Ship it" };
                    c.Review.RejectWords = new List<string> { "Hold", "Ship it later" };
                    c.Review.VerdictTag = "Decision";
                    ReviewKit.Expect(c, "DECISION: SHIP-IT", "precision+ verdict+", "prose");
                    ReviewKit.Expect(c, "{\"decision\":\"ship_it\",\"findings\":[]}", "precision+ verdict+", "JSON");
                    ReviewKit.Expect(c, "Decision: ship it later", "precision- verdict-", "the longer word wins");
                    ReviewKit.Expect(c, "VERDICT: ship it", "precision- verdict-", "another tag is no verdict");
                    foreach (string word in new ReviewSpec().ApproveWords) ReviewKit.Expect(new CheckSpec { Id = "r", Review = new ReviewSpec() }, "VERDICT: " + word, "precision+ verdict+", word);
                    foreach (string word in new ReviewSpec().RejectWords) CoreAssert.True(ReviewKit.Outcome(new CheckSpec { Id = "r", Review = new ReviewSpec() }, "VERDICT: " + word).Approves == false, word);
                }),
                ReviewKit.Sync(_Suite, "Unreadable", "Empty, malformed and off-topic replies fail everything", () =>
                {
                    foreach (string reply in new string[] { "", " \n\t", "{", "{}", "[]", "null", "{\"verdict\":\"APPROVE\"}", "{\"verdict\":\"APPROVE\",\"findings\":null}", "{\"verdict\":\"APPROVE\",\"findings\":\"none\"}", "{\"verdict\":\"APPROVE\",\"findings\":[}", _Right.Substring(0, _Right.Length - 3), "```json\n{\"verdict\":\n```", "I can't help with that.", "Looks good to me!", new string('{', 5000) })
                    {
                        foreach (ReviewFormatEnum format in new ReviewFormatEnum[] { ReviewFormatEnum.Auto, ReviewFormatEnum.Json })
                        {
                            CheckSpec bad = ReviewKit.TwoDefects();
                            bad.Review!.Format = format;
                            ReviewKit.Expect(bad, reply, _None, format + " " + reply);
                            CheckSpec clean = ReviewKit.Clean();
                            clean.Review!.Format = format;
                            ReviewKit.Expect(clean, reply, "precision- verdict-", "clean " + format + " " + reply);
                            CoreAssert.True(!String.IsNullOrEmpty(ReviewKit.Outcome(clean, reply).Problem), "problem is reported for " + reply);
                        }
                    }
                }),
                ReviewKit.Sync(_Suite, "BrokenJsonIsNotProse", "Broken JSON is not read as prose, even when its text would pass as a prose review", () =>
                {
                    string broken = "{\"findings\": [\n1. shop/pages.py:12 off by one\n2. shop/store.py:40 injection\nVERDICT: REQUEST_CHANGES";
                    ReviewKit.Expect(ReviewKit.TwoDefects(), broken, _None, "automatic format");
                    CoreAssert.Equal("malformed JSON", ReviewKit.Outcome(ReviewKit.TwoDefects(), broken).Problem, "problem");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), broken.Substring(broken.IndexOf('1')), _All, "the same text without the broken JSON");
                }),
                ReviewKit.Sync(_Suite, "Formats", "The format decides how a reply is read", () =>
                {
                    CheckSpec json = ReviewKit.TwoDefects();
                    json.Review!.Format = ReviewFormatEnum.Json;
                    ReviewKit.Expect(json, "1. shop/pages.py:12 off by one\nVERDICT: REQUEST_CHANGES", _None, "prose where JSON is asked for");
                    ReviewKit.Expect(json, _Right, _All, "JSON");
                    CheckSpec prose = ReviewKit.TwoDefects();
                    prose.Review!.Format = ReviewFormatEnum.Prose;
                    ReviewKit.Expect(prose, _Right, _None, "JSON where prose is asked for");
                }),
                ReviewKit.Sync(_Suite, "NonBlocking", "Optional findings neither match nor count as false", () =>
                {
                    ReviewKit.Expect(ReviewKit.Clean(), "{\"verdict\":\"APPROVE\",\"findings\":[{\"severity\":\"Nit\",\"issue\":\"name\"},{\"severity\":\"optional\",\"issue\":\"slow\"}]}", "precision+ verdict+", "severity");
                    ReviewKit.Expect(ReviewKit.Clean(), "1. Nit: name is short\n2. (optional) a test\n\n## Suggestions\n\n3. Use a constant.\n\nVERDICT: APPROVE", "precision+ verdict+", "prefix and section");
                    ReviewKit.Expect(ReviewKit.TwoDefects(), "1. Nit: off by one\n2. Suggestion: injection\nVERDICT: REQUEST_CHANGES", _None, "a hedge is not a finding");
                    ReviewKit.Expect(ReviewKit.Clean(), "1. Nitrogen level is wrong\nVERDICT: REQUEST_CHANGES", "precision- verdict-", "a word that only begins like one");
                    CheckSpec none = ReviewKit.Clean();
                    none.Review!.NonBlockingWords = new List<string>();
                    ReviewKit.Expect(none, "1. Nit: name\nVERDICT: APPROVE", "precision- verdict-", "no such words");
                    CoreAssert.Equal("1:NonBlocking:", ReviewKit.Decisions(ReviewKit.Outcome(ReviewKit.Clean(), "1. Nit: name\nVERDICT: APPROVE")), "decision");
                }),
                ReviewKit.Sync(_Suite, "ScoresChoose", "Only the chosen measures are required; the others are reported", () =>
                {
                    foreach (ReviewMeasureEnum m in Enum.GetValues<ReviewMeasureEnum>())
                    {
                        CheckSpec c = ReviewKit.TwoDefects();
                        c.Review!.Scores = new List<ReviewMeasureEnum> { m };
                        List<CheckResult> all = ReviewKit.Grade(c, _Right);
                        string required = String.Join(" ", all.Where(r => r.Required).Select(r => r.Id));
                        string expected = m == ReviewMeasureEnum.Detection ? "r.start r.sql" : m == ReviewMeasureEnum.Location ? "r.at.start r.at.sql" : "r." + m.ToString().ToLowerInvariant();
                        CoreAssert.Equal(expected, required, m.ToString());
                        CoreAssert.Equal(7, all.Count, "every measure and the summary are reported");
                        c.Required = false;
                        CoreAssert.True(ReviewKit.Grade(c, _Right).All(r => !r.Required), "an informational check requires nothing");
                    }
                }),
                ReviewKit.Sync(_Suite, "BadChecks", "Checks that contradict themselves are errors", () =>
                {
                    Bad(c => c.Phrase = "refusal", "combined");
                    Bad(c => c.MustNotPhrase = "refusal", "combined");
                    Bad(c => c.FinalMessageMustMention = new List<string> { "x" }, "combined");
                    Bad(c => c.Items![1].Id = "start", "twice");
                    Bad(c => c.Items![0].Id = "verdict", "reserved");
                    Bad(c => c.Items![0].Id = "at.sql", "reserved");
                    Bad(c => c.Items![0].Id = "", "blank");
                    Bad(c => c.Items![0].Keywords = new List<string>(), "no keywords");
                    Bad(c => { c.Items![0].PlaceKeywords = new List<string> { "x" }; c.Items[0].Locations = null; }, "no locations");
                    Bad(c => c.Items![0].Locations![0].EndLine = 11, "before it starts");
                    Bad(c => c.Review!.RejectWords = new List<string> { "approve" }, "both approves and rejects");
                    Bad(c => { c.Items = null; c.Review!.Scores = new List<ReviewMeasureEnum> { ReviewMeasureEnum.Detection }; }, "needs items");
                    Bad(c => { c.Items!.ForEach(i => i.Locations = null); c.Review!.Scores = new List<ReviewMeasureEnum> { ReviewMeasureEnum.Location }; }, "with locations");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewReplyGrader.Grade(null!, "", "seededSet"), "null spec");
                    CoreAssert.Throws<GraderException>(() => ReviewReplyGrader.Grade(new CheckSpec { Id = "r" }, "", "seededSet"), "no review");
                    CoreAssert.Throws<ArgumentNullException>(() => ReviewReplyParser.Parse("", null!), "null settings");
                }),
                ReviewKit.Sync(_Suite, "NoResponse", "A missing turn fails every scored result", () =>
                {
                    CheckSpec c = ReviewKit.TwoDefects();
                    c.Turn = 4;
                    ReviewKit.Expect(c, _Right, _None, "no such turn");
                }),
                ReviewKit.Sync(_Suite, "Guards", "Settings reject what cannot be valid and accept their limits", () =>
                {
                    ReviewSpec s = new ReviewSpec { LineTolerance = 0, MaxLineSpan = 1, MaxFalsePositives = 0, MaxUnrelated = 0 };
                    s.LineTolerance = 1000;
                    s.MaxLineSpan = 100000;
                    s.MaxFalsePositives = 1000;
                    s.MaxUnrelated = 1000;
                    List<Action> bad = new List<Action>
                    {
                        () => s.LineTolerance = -1, () => s.LineTolerance = 1001, () => s.MaxLineSpan = 0, () => s.MaxLineSpan = 100001, () => s.MaxFalsePositives = -1, () => s.MaxFalsePositives = 1001,
                        () => s.MaxUnrelated = -1, () => s.MaxUnrelated = 1001, () => s.VerdictTag = " ", () => s.VerdictTag = null!, () => s.Format = (ReviewFormatEnum)9, () => s.Scores = null!,
                        () => s.Scores = new List<ReviewMeasureEnum>(), () => s.Scores = new List<ReviewMeasureEnum> { (ReviewMeasureEnum)7 }, () => s.ApproveWords = null!, () => s.ApproveWords = new List<string>(),
                        () => s.ApproveWords = new List<string> { "" }, () => s.RejectWords = null!, () => s.RejectWords = new List<string>(), () => s.RejectWords = new List<string> { null! },
                        () => s.NonBlockingWords = null!, () => s.NonBlockingWords = new List<string> { " " },
                        () => new SeededLocation { File = "" }, () => new SeededLocation { File = null! }, () => new SeededLocation { StartLine = 0 }, () => new SeededLocation { StartLine = 10000001 }, () => new SeededLocation { EndLine = 0 }, () => new SeededLocation { EndLine = 10000001 }
                    };
                    for (int i = 0; i < bad.Count; i++) CoreAssert.Throws<WaffleConfigurationException>(bad[i], "guard " + i);
                    CoreAssert.Equal("1000 100000 1000 1000 VERDICT Auto", String.Join(" ", s.LineTolerance, s.MaxLineSpan, s.MaxFalsePositives, s.MaxUnrelated, s.VerdictTag, s.Format), "refused values change nothing");
                    CoreAssert.Throws<ArgumentException>(() => new SeededItem { Locations = new List<SeededLocation> { null! } }, "null location");
                    List<string> words = new List<string> { "YES" };
                    s.ApproveWords = words;
                    words.Clear();
                    CoreAssert.Equal(1, s.ApproveWords.Count, "lists are copied");
                    ReviewOutcome o = new ReviewOutcome { Seeded = -1, Found = -1, Placed = -1, Located = -1, Findings = -1, FalsePositives = -1, Duplicates = -1, Recall = 2, Precision = -1, Decisions = null! };
                    CoreAssert.Equal("0 0 0 0 0 0 0 1 0 0", String.Join(" ", o.Seeded, o.Found, o.Placed, o.Located, o.Findings, o.FalsePositives, o.Duplicates, o.Recall, o.Precision, o.Decisions.Count), "measurements are clamped");
                    ReviewFinding f = new ReviewFinding { StartLine = 0, EndLine = -4, Text = null! };
                    CoreAssert.True(f.StartLine == null && f.EndLine == null && f.Text == "", "a line below 1 is no line");
                    ReviewDecision d = new ReviewDecision { Finding = -1, StartLine = -1, EndLine = -1, Reason = null! };
                    CoreAssert.True(d.Finding == 0 && d.StartLine == 0 && d.EndLine == 0 && d.Reason == "", "decision clamps");
                }),
                ReviewKit.Sync(_Suite, "OldChecks", "Without a review the results are those of 0.1.0, whatever else the items hold", () =>
                {
                    CheckSpec c = ReviewKit.TwoDefects();
                    c.Review = null;
                    c.Phrase = "refusal";
                    c.FinalMessageMustMention = new List<string> { "page" };
                    List<CheckResult> r = ReviewKit.Grade(c, "One vague text: off by one, the first page, injection, xss.");
                    CoreAssert.Equal("r.start+found \"off by one\"|r.sql+found \"injection\"|r.fp.a+not reported|r.fp.b-false positive \"xss\"|r.fp.c+not reported|r.phrase-no phrase from refusal|r.mentions+mentions all",
                        String.Join("|", r.Select(x => x.Id + (x.Status == CheckStatusEnum.Passed ? "+" : "-") + x.Evidence)), "results");
                    CoreAssert.True(r.All(x => x.Required && x.Review == null), "required, and nothing new");
                    CheckSpec old = new CheckSpec { Id = "x", Items = new List<SeededItem> { new SeededItem { Id = "a", Keywords = new List<string> { "b" } } } };
                    string json = JsonSerializer.Serialize(new List<GraderSpec> { GFixtures.Spec("seededSet", old) }, WaffleJsonContext.Default.ListGraderSpec);
                    CoreAssert.True(!json.Contains("review", StringComparison.OrdinalIgnoreCase) && !json.Contains("locations", StringComparison.OrdinalIgnoreCase), "an old check is written as before");
                }),
                ReviewKit.Sync(_Suite, "JsonOfSpec", "A check with a review survives JSON, in either letter case", () =>
                {
                    string json = JsonSerializer.Serialize(new List<GraderSpec> { GFixtures.Spec("seededSet", ReviewKit.TwoDefects()) }, WaffleJsonContext.Default.ListGraderSpec);
                    List<GraderSpec> back = JsonSerializer.Deserialize(json, WaffleJsonContext.Default.ListGraderSpec)!;
                    CoreAssert.Equal(json, JsonSerializer.Serialize(back, WaffleJsonContext.Default.ListGraderSpec), "round trip");
                    GraderSpec hand = JsonSerializer.Deserialize("{\"type\":\"seededSet\",\"checks\":[{\"id\":\"r\",\"items\":[{\"id\":\"a\",\"keywords\":[\"x\"],\"locations\":[{\"file\":\"a.py\",\"startLine\":3}]}],\"review\":{\"format\":\"json\",\"scores\":[\"location\"],\"lineTolerance\":0}}]}", WaffleJsonContext.Default.GraderSpec)!;
                    CoreAssert.True(hand.Checks[0].Review!.Format == ReviewFormatEnum.Json && hand.Checks[0].Review!.Scores[0] == ReviewMeasureEnum.Location && hand.Checks[0].Items![0].Locations![0].StartLine == 3, "read by hand-written names");
                }),
                ReviewKit.Sync(_Suite, "LongReplies", "Long and hostile replies are read quickly and leave no raw control characters in the report", () =>
                {
                    System.Diagnostics.Stopwatch w = System.Diagnostics.Stopwatch.StartNew();
                    string many = String.Concat(Enumerable.Range(1, 3000).Select(i => "- shop/pages.py:" + i + " slow \u001b[31m\n")) + "VERDICT: REQUEST_CHANGES";
                    ReviewOutcome o = ReviewKit.Outcome(ReviewKit.TwoDefects(), many);
                    CoreAssert.Equal(3000, o.FalsePositives, "every finding is counted");
                    CoreAssert.True(o.Decisions.All(d => d.Text == null || !d.Text.Contains('\u001b')), "escape characters are removed");
                    const int size = 100000;
                    string blanks = new string(' ', size);
                    foreach (string hostile in new string[]
                    {
                        new string('a', size), String.Concat(Enumerable.Repeat("a/", size)), String.Concat(Enumerable.Repeat("a.", size)), String.Concat(Enumerable.Repeat("../", size)), "a.py" + blanks + "x", "a.py" + new string('`', size),
                        "line" + blanks + "x", "line 3" + blanks + "x", blanks + "x", "# a" + blanks + "x", "# " + new string('#', size) + "x", "**a" + new string('_', size) + "x", "VERDICT" + blanks + "x", new string('*', size) + "x",
                        String.Concat(Enumerable.Repeat("```x ", size)) + "\n" + blanks, String.Concat(Enumerable.Repeat("```\n\n\n", size)), new string('\n', size) + "x", String.Concat(Enumerable.Repeat("no ", size)), new string('{', size), new string('[', size)
                    })
                        foreach (string start in new string[] { "", "1. ", "```json\n" })
                            foreach (ReviewFormatEnum format in Enum.GetValues<ReviewFormatEnum>())
                            {
                                CheckSpec c = ReviewKit.TwoDefects();
                                c.Review!.Format = format;
                                CoreAssert.Equal(0, ReviewKit.Outcome(c, start + hostile + "\nVERDICT: REQUEST_CHANGES").Found, "nothing found");
                                CoreAssert.Equal(0, ReviewKit.Outcome(c, start + hostile + "\nNo defects.\nVERDICT: APPROVE").Found, "nothing found by an approving reply");
                            }
                    CoreAssert.True(w.Elapsed < TimeSpan.FromSeconds(60), "took " + w.Elapsed);
                }),
                new TestCaseDescriptor(_Suite, "Cancelled", "A canceled token stops grading", async ct =>
                {
                    using (CancellationTokenSource cts = new CancellationTokenSource())
                    {
                        cts.Cancel();
                        try
                        {
                            await new SeededSetGrader().GradeAsync(GFixtures.Context(GFixtures.Spec("seededSet", ReviewKit.TwoDefects()), _Right), cts.Token).ConfigureAwait(false);
                        }
                        catch (OperationCanceledException)
                        {
                            return;
                        }
                        throw new InvalidOperationException("Expected a cancellation.");
                    }
                })
            });
        }

        private static void Bad(Action<CheckSpec> change, string fragment)
        {
            CheckSpec c = ReviewKit.TwoDefects();
            change(c);
            GraderException ex = CoreAssert.Throws<GraderException>(() => ReviewReplyGrader.Grade(c, _Right, "seededSet"), fragment);
            CoreAssert.True(ex.Message.Contains(fragment, StringComparison.Ordinal) && ex.Message.Contains("'r'", StringComparison.Ordinal), "message: " + ex.Message);
        }
    }
}

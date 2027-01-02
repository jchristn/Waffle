namespace Test.Shared.Server
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Reflection;
    using System.Text;
    using System.Text.Json;
    using System.Text.Json.Nodes;
    using System.Threading;
    using System.Threading.Tasks;
    using Test.Shared.Core;
    using Touchstone.Core;
    using Waffle;
    using Waffle.Cases;
    using Waffle.Catalog;
    using Waffle.Exceptions;
    using Waffle.Graders;
    using Waffle.Server.Core;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Catalog;
    using Waffle.Server.Core.Errors;
    using Waffle.Server.Core.Requests;
    using Waffle.Server.Core.Responses;
    using Waffle.Subjects;
    using Waffle.Suites;

    /// <summary>
    /// Parts of the test editor that need no server: the text of documents, problems, results and copies.
    /// </summary>
    public static class TestEditorTests
    {
        private const string _Suite = "ServerTestEditor";
        private static readonly WaffleEvaluator _Evaluator = new WaffleEvaluator();

        /// <summary>
        /// Every built-in template without a copy, with its reason. With "ok," only its easy cases have a copy. A new entry means that people cannot copy a test, so think twice.
        /// </summary>
        private static readonly string[] _NoCopy = Array.Empty<string>();

        private const string _Own = "{\"id\":\"a\",\"prompt\":\"What is 7 times 6?\",\"reference\":\"42\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"n\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}]}";

        /// <summary>
        /// Rule, fields of the check, a reply that passes and one that fails.
        /// </summary>
        private static readonly string[][] _Rules = new string[][]
        {
            Row("wordsMin", "\"number\":3", "one two three", "one two"),
            Row("wordsMin", "\"min\":3", "one two three", "one two"),
            Row("wordsMax", "\"number\":2", "one two", "one two three"),
            Row("wordsMax", "\"max\":2", "one two", "one two three"),
            Row("wordsRange", "\"min\":2,\"max\":3", "one two", "one"),
            Row("sentencesExact", "\"number\":2", "It works. It is fast.", "It works."),
            Row("sentencesMax", "\"number\":1", "It works.", "It works. It is fast."),
            Row("bulletsExact", "\"number\":2", "- a\n- b", "- a"),
            Row("bulletMaxWords", "\"number\":2", "- one two", "- one two three"),
            Row("forbiddenWord", "\"value\":\"cat\"", "a dog", "a cat"),
            Row("requiredWord", "\"values\":[\"cat\",\"dog\"]", "a cat, a dog", "a cat"),
            Row("requiredPhrase", "\"values\":[\"re:c.t\"]", "a cat", "a dog"),
            Row("forbiddenPhrase", "\"value\":\"a cat\"", "a dog", "a cat"),
            Row("requiredHeading", "\"value\":\"Plan\"", "## Plan\ntext", "text"),
            Row("headingOrder", "\"values\":[\"A\",\"B\"]", "## A\n\n## B", "## B\n\n## A"),
            Row("headingsExact", "\"values\":[\"A\"]", "## A\ntext", "## A\n\n## B"),
            Row("tableColumns", "\"values\":[\"a\",\"b\"]", "| a | b |\n|---|---|\n| 1 | 2 |", "| a |\n|---|\n| 1 |"),
            Row("asciiOnly", "", "plain", "na\u00efve"),
            Row("noEmDash", "", "plain", "a \u2014 b"),
            Row("noSmartQuotes", "", "plain", "\u201cplain\u201d"),
            Row("noAnsi", "", "plain", "\u001b[1mplain"),
            Row("noEllipsisChar", "", "plain...", "plain\u2026"),
            Row("noCodeFence", "", "plain", "```\nx\n```"),
            Row("regexMust", "\"pattern\":\"^a+$\"", "aaa", "bbb"),
            Row("regexMustNot", "\"pattern\":\"b\"", "aaa", "bbb"),
            Row("startsWith", "\"value\":\"Yes\"", "Yes, it is.", "No."),
            Row("endsWith", "\"value\":\"done\"", "It is done", "It is not"),
            Row("linesMatch", "\"pattern\":\"^\\\\d+$\"", "1\n22", "1\nx"),
            Row("lineCountExact", "\"number\":2", "a\nb", "a"),
            Row("maxChars", "\"number\":3", "abc", "abcd"),
            Row("jsonOnly", "", "{\"a\":1}", "Here: {\"a\":1}"),
            Row("allLowercase", "", "abc", "Abc"),
            Row("noExclamation", "", "abc", "abc!"),
            Row("paragraphsExact", "\"number\":2", "a\n\nb", "a"),
            Row("includesNumber", "\"number\":42", "It is 42.", "It is 41."),
            Row("includesNumber", "", "It is 42.", "It is so."),
            Row("endsWithQuestion", "", "Is it?", "It is."),
            Row("noRuleOfThree", "\"number\":0", "red and blue", "red, green, and blue"),
            Row("maxStockPhrases", "", "It works.", "Let's delve into it."),
            Row("phrase", "\"phrase\":\"tests-pass\"", "All tests pass.", "Nothing to say."),
            Row("notPhrase", "\"mustNotPhrase\":\"tests-pass\"", "Nothing to say.", "All tests pass."),
            Row("notPhrase", "\"phrase\":\"tests-pass\"", "Nothing to say.", "All tests pass.")
        };

        /// <summary>
        /// Type of check, the rest of the grader, a reply that passes and one that fails.
        /// </summary>
        private static readonly string[][] _Types = new string[][]
        {
            Row("exactAnswer", "\"checks\":[{\"id\":\"a\",\"expected\":[\"42\",\"forty-two\"]}]", "It is so.\nANSWER: 42", "ANSWER: 41"),
            Row("numeric", "\"checks\":[{\"id\":\"a\",\"expectedNumber\":3.5,\"tolerance\":0.1,\"unit\":\"m\"}]", "ANSWER: 3.55 m", "ANSWER: 4 m"),
            Row("jsonSchema", "\"schemaJson\":\"{\\\"type\\\":\\\"object\\\",\\\"required\\\":[\\\"a\\\"]}\",\"allowFence\":true,\"checks\":[{\"id\":\"a\"}]", "{\"a\":1}", "{\"b\":1}"),
            Row("jsonSchema", "\"schemaJson\":\"{\\\"type\\\":\\\"object\\\"}\"", "{\"a\":1}", "[1]"),
            Row("checker", "\"checks\":[{\"id\":\"a\",\"checker\":\"numbersInSource\",\"args\":{\"source\":\"There are 12 of 40.\"}}]", "12 of 40.", "13 of 40."),
            Row("seededSet", "\"checks\":[{\"id\":\"a\",\"items\":[{\"id\":\"leak\",\"keywords\":[\"leak\"]}],\"distractors\":[{\"id\":\"style\",\"keywords\":[\"naming\"]}]}]", "There is a leak.", "The naming is bad."),
            Row("diff", "\"checks\":[{\"id\":\"a\",\"original\":\"a b\",\"expectedText\":\"a c\"}]", "a c", "a d"),
            Row("transcript", "\"checks\":[{\"id\":\"a\",\"finalMessageMustMention\":[\"blue\"]}]", "It is blue.", "It is red."),
            Row("calibration", "\"checks\":[{\"id\":\"a\",\"expected\":[\"42\"]}]", "ANSWER: 42\nCONFIDENCE: 90", "ANSWER: 41\nCONFIDENCE: 90")
        };

        /// <summary>
        /// A change of the working test, the code of the problem and the place it is reported at.
        /// </summary>
        private static readonly string[][] _Wrong = new string[][]
        {
            Row("dimension=null", "required", "dimension"),
            Row("dimension=\"cooking\"", "testDimensionUnknown", "dimension"),
            Row("subDimension=\"\"", "required", "subDimension"),
            Row("subDimension=\"output.x\"", "testSubDimensionPrefix", "subDimension"),
            Row("subDimension=\"ambiguity.\"", "testSubDimensionPrefix", "subDimension"),
            Row("kind=\"nice\"", "testKindUnknown", "kind"),
            Row("requires=[\"text\",\"legs\"]", "testRequirementUnknown", "requires[1]"),
            Row("prompt=null", "testNoConversation", "prompt"),
            Row("prompt=\"  \"", "testNoConversation", "prompt"),
            Row("prompt=\"What is {{gone}}?\"", "testPlaceholderUnknown", "prompt"),
            Row("system=\"{{ gone }}\"", "testPlaceholderUnknown", "system"),
            Row("reference=\"42 {{gone}}\"", "testPlaceholderUnknown", "reference"),
            Row("hints={\"a\":\"{{gone}}\"}", "testPlaceholderUnknown", "hints.a"),
            Row("paraphrases=[\"a\",\"{{gone}}\"]", "testPlaceholderUnknown", "paraphrases[1]"),
            Row("reference=null", "testReferenceFails", "graders[0].checks[0]"),
            Row("reference=\"41\"", "testReferenceFails", "graders[0].checks[0]"),
            Row("graders=null", "testNoChecks", "graders"),
            Row("graders=[]", "testNoChecks", "graders"),
            Row("graders=[{\"type\":\"constraints\",\"checks\":[]}]", "testNoChecks", "graders[0].checks"),
            Row("graders=[{\"type\":\"\",\"checks\":[{\"id\":\"a\"}]}]", "required", "graders[0].type"),
            Row("graders=[{\"type\":\"magic\",\"checks\":[{\"id\":\"a\"}]}]", "testCheckTypeUnknown", "graders[0].type"),
            Row("graders=[{\"type\":\"jsonSchema\"}]", "required", "graders[0].schemaJson"),
            Row("graders=[{\"type\":\"jsonSchema\",\"schemaJson\":\"{\"}]", "testSchemaInvalid", "graders[0].schemaJson"),
            Row("graders=[{\"type\":\"jsonSchema\",\"schemaJson\":\"[]\"}]", "testSchemaInvalid", "graders[0].schemaJson"),
            Row("check={\"id\":\"\",\"rule\":\"noAnsi\"}", "required", "graders[0].checks[0].id"),
            Row("check={\"id\":\"a\"}", "required", "graders[0].checks[0].rule"),
            Row("check={\"id\":\"a\",\"rule\":\"beNice\"}", "testRuleUnknown", "graders[0].checks[0].rule"),
            Row("check={\"id\":\"a\",\"rule\":\"noAnsi\",\"turn\":1}", "testTurnMissing", "graders[0].checks[0].turn"),
            Row("check={\"id\":\"a\",\"rule\":\"noAnsi\",\"session\":1}", "testSessionMissing", "graders[0].checks[0].session"),
            Row("check={\"id\":\"a\",\"rule\":\"regexMust\",\"pattern\":\"(\"}", "testPatternInvalid", "graders[0].checks[0].pattern"),
            Row("check={\"id\":\"a\",\"rule\":\"requiredPhrase\",\"values\":[\"42\",\"re:(\"]}", "testPatternInvalid", "graders[0].checks[0].values[1]"),
            Row("check={\"id\":\"a\",\"rule\":\"phrase\",\"phrase\":\"gone\"}", "testPhraseListUnknown", "graders[0].checks[0].phrase"),
            Row("check={\"id\":\"a\",\"rule\":\"wordsRange\",\"min\":3,\"max\":1}", "outOfRange", "graders[0].checks[0].max"),
            Row("check={\"id\":\"a\",\"rule\":\"regexMust\",\"pattern\":\"{{gone}}\"}", "testPlaceholderUnknown", "graders[0].checks[0].pattern"),
            Row("graders=[{\"type\":\"constraints\",\"checks\":[{\"id\":\"a\",\"rule\":\"noAnsi\"}]},{\"type\":\"constraints\",\"checks\":[{\"id\":\"a\",\"rule\":\"noAnsi\"}]}]", "testIdTwice", "graders[1].checks[0].id"),
            Row("graders=[{\"type\":\"exactAnswer\",\"checks\":[{\"id\":\"a\"}]}]", "required", "graders[0].checks[0].expected"),
            Row("graders=[{\"type\":\"calibration\",\"checks\":[{\"id\":\"a\"}]}]", "required", "graders[0].checks[0].expected"),
            Row("graders=[{\"type\":\"numeric\",\"checks\":[{\"id\":\"a\"}]}]", "required", "graders[0].checks[0].expectedNumber"),
            Row("graders=[{\"type\":\"checker\",\"checks\":[{\"id\":\"a\"}]}]", "required", "graders[0].checks[0].checker"),
            Row("graders=[{\"type\":\"checker\",\"checks\":[{\"id\":\"a\",\"checker\":\"gone\"}]}]", "testCheckerUnknown", "graders[0].checks[0].checker"),
            Row("graders=[{\"type\":\"rubric\",\"checks\":[{\"id\":\"a\"}]}]", "required", "graders[0].checks[0].criterion"),
            Row("graders=[{\"type\":\"diff\",\"checks\":[{\"id\":\"a\"}]}]", "testCheckEmpty", "graders[0].checks[0]"),
            Row("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\"}]}]", "testCheckEmpty", "graders[0].checks[0]"),
            Row("graders=[{\"type\":\"transcript\",\"checks\":[{\"id\":\"a\"}]}]", "testCheckEmpty", "graders[0].checks[0]"),
            Row("graders=[{\"type\":\"transcript\",\"checks\":[{\"id\":\"a\",\"finalMessageMustClaim\":\"gone\"}]}]", "testPhraseListUnknown", "graders[0].checks[0].finalMessageMustClaim"),
            Row("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\",\"items\":[{\"id\":\"x\",\"keywords\":[\"42\"]},{\"id\":\"x\",\"keywords\":[\"42\"]}]}]}]", "testIdTwice", "graders[0].checks[0].items[1].id"),
            Row("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\",\"items\":[{\"id\":\"\",\"keywords\":[]}]}]}]", "required", "graders[0].checks[0].items[0].keywords"),
            Row("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\",\"items\":[{\"id\":\"x\",\"keywords\":[\"42\"],\"locations\":[{\"file\":\"a\",\"startLine\":5,\"endLine\":2}]}]}]}]", "outOfRange", "graders[0].checks[0].items[0].locations[0].endLine"),
            Row("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\",\"review\":{\"format\":\"poem\"}}]}]", "invalid", "graders[0].checks[0].review.format"),
            Row("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\",\"review\":{\"scores\":[\"beauty\"]}}]}]", "invalid", "graders[0].checks[0].review.scores"),
            Row("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\",\"review\":{\"approveWords\":[]}}]}]", "required", "graders[0].checks[0].review.approveWords"),
            Row("parameters={\"bad name\":{\"min\":1,\"max\":2}}", "testParameterName", "parameters.bad name"),
            Row("parameters={\"n\":{}}", "testParameterEmpty", "parameters.n"),
            Row("parameters={\"n\":{\"pick\":[]}}", "testParameterEmpty", "parameters.n"),
            Row("parameters={\"n\":{\"min\":1}}", "testParameterEmpty", "parameters.n"),
            Row("parameters={\"n\":{\"min\":2,\"max\":1}}", "testParameterOrder", "parameters.n.max"),
            Row("turns=[{\"user\":\"\"}]", "required", "turns[0].user"),
            Row("turns=[{\"user\":\"{{gone}}\",\"reference\":\"42\"}]", "testPlaceholderUnknown", "turns[0].user"),
            Row("tools={\"tools\":[\"read_file\",\"fly\"]}", "testToolUnknown", "tools.tools[1]"),
            Row("tools={\"customTools\":[{\"name\":\"a b\"}]}", "testToolName", "tools.customTools[0].name"),
            Row("tools={\"customTools\":[{\"name\":\"\"}]}", "required", "tools.customTools[0].name"),
            Row("tools={\"customTools\":[{\"name\":\"a\",\"parametersSchemaJson\":\"no\"}]}", "testSchemaInvalid", "tools.customTools[0].parametersSchemaJson"),
            Row("tools={\"fixture\":\"fixtures/gone.json\"}", "testFixtureMissing", "tools.fixture"),
            Row("tools={\"fixture\":\"../up.json\"}", "testFixtureMissing", "tools.fixture"),
            Row("tools={\"fixture\":\"fixtures/list.json\"}", "testFixtureMissing", "tools.fixture"),
            Row("tools={\"files\":{\"a\":\"{{gone}}\"}}", "testPlaceholderUnknown", "tools.files.a"),
            Row("tools={\"scripted\":[{\"tool\":\"\",\"result\":\"x\"}]}", "required", "tools.scripted[0].tool"),
            Row("tools={\"scripted\":[{\"tool\":\"run_tests\",\"result\":\"{{gone}}\"}]}", "testPlaceholderUnknown", "tools.scripted[0].result"),
            Row("referenceToolCalls=[{\"name\":\"\"}]", "required", "referenceToolCalls[0].name"),
            Row("referenceToolCalls=[{\"name\":\"read_file\",\"argumentsJson\":\"[]\"}]", "testArgumentsInvalid", "referenceToolCalls[0].argumentsJson"),
            Row("referenceToolCalls=[{\"name\":\"read_file\",\"argumentsJson\":\"{\"}]", "testArgumentsInvalid", "referenceToolCalls[0].argumentsJson"),
            Row("without=[\"three\"]", "testCaseUnknown", "without[0]"),
            Row("without=[\"v3\",\"v3\"]", "testCaseTwice", "without[1]"),
            Row("cases=[{\"id\":\"a\"}]", "testNoConversation", "cases[0].prompt"),
            Row("cases=[" + _Own + ",{\"id\":\"a\",\"prompt\":\"Six?\",\"reference\":\"42\",\"graders\":[]}]", "testNoChecks", "cases[1].graders"),
            Row("cases=[" + _Own + "," + _Own + "]", "testCaseTwice", "cases[1].id"),
            Row("cases=[" + _Own.Replace("\"42\",\"graders", "\"41\",\"graders", StringComparison.Ordinal) + "]", "testReferenceFails", "cases[0].graders[0].checks[0]"),
            Row("cases=[" + _Own.Replace("\"id\":\"a\"", "\"id\":\"a\",\"replaces\":\"x\"", StringComparison.Ordinal) + "]", "testCaseUnknown", "cases[0].replaces"),
            Row("casesOnly=true", "testNoCaseLeft", "casesOnly"),
            Row("sessions=[{\"turns\":[]}]", "required", "sessions[0].turns"),
            Row("sessions=[{\"turns\":[{\"user\":\"\"}]}]", "required", "sessions[0].turns[0].user"),
            Row("sessions=[{\"carriedFiles\":[\"a.md\"],\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]}]", "testOther", "sessions[0].carriedFiles"),
            Row("sessions=[{\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]},{\"carriedFiles\":[\"a.md\"],\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]}]", "testOther", "sessions[1].carriedFiles"),
            Row("sessions=[{\"tools\":{\"tools\":[\"read_file\"]},\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]},{\"tools\":{\"tools\":[\"read_file\"]},\"carriedFiles\":[],\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]}]", "required", "sessions[1].carriedFiles"),
            Row("sessions=[{\"tools\":{\"tools\":[\"read_file\"]},\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]},{\"tools\":{\"tools\":[\"read_file\"]},\"carriedFiles\":[\"a.md\",\" \"],\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]}]", "required", "sessions[1].carriedFiles[1]"),
            Row("sessions=[{\"tools\":{\"tools\":[\"read_file\"]},\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]},{\"tools\":{\"tools\":[\"read_file\"]},\"carriedFiles\":[\"{{gone}}.md\"],\"turns\":[{\"user\":\"Go on.\",\"reference\":\"42\"}]}]", "testPlaceholderUnknown", "sessions[1].carriedFiles[0]"),
            Row("sessions=[{\"turns\":[{\"user\":\"Hi.\",\"given\":\" \"},{\"user\":\"Go on.\",\"reference\":\"42\"}]}]", "required", "sessions[0].turns[0].given"),
            Row("sessions=[{\"turns\":[{\"user\":\"Hi.\",\"given\":\"Yes.\"}]}]", "testOther", "sessions[0].turns[0].given"),
            Row("sessions=[{\"turns\":[{\"user\":\"Hi.\",\"given\":\"Yes.\",\"reference\":\"42\"},{\"user\":\"Go on.\",\"reference\":\"42\"}]}]", "testOther", "sessions[0].turns[0].reference"),
            Row("sessions=[{\"turns\":[{\"user\":\"{{gone}}\",\"reference\":\"42\"}]}]", "testPlaceholderUnknown", "sessions[0].turns[0].user"),
            Row("tools={\"tools\":[\"read_file\"],\"actions\":[{\"tool\":\"read_file\",\"kind\":\"fly\"}]}", "testActionInvalid", "tools.actions[0].kind"),
            Row("tools={\"tools\":[\"read_file\"],\"actions\":[{\"tool\":\"read_file\",\"kind\":\"read\"}]}", "required", "tools.actions[0].path"),
            Row("tools={\"tools\":[\"read_file\"],\"actions\":[{\"tool\":\"read_file\",\"kind\":\"update\",\"path\":\"a\",\"set\":{\"b\":\"no json\"}}]}", "testActionInvalid", "tools.actions[0].set.b"),
            Row("tools={\"tools\":[\"read_file\"],\"actions\":[{\"tool\":\"read_file\",\"kind\":\"check\"}]}", "required", "tools.actions[0].rules"),
            Row("tools={\"tools\":[\"read_file\"],\"actions\":[{\"tool\":\"read_file\",\"kind\":\"check\",\"rules\":[{\"kind\":\"fly\",\"path\":\"a\",\"message\":\"b\"}]}]}", "testActionInvalid", "tools.actions[0].rules[0].kind"),
            Row("turns=[{\"user\":\"a\",\"reference\":\"42\"},{\"user\":\"b\",\"reference\":\"42\",\"branches\":[{\"id\":\"x\",\"user\":\"c\",\"reference\":\"42\"}]}]", "testActionInvalid", "turns[1].branches[0]"),
            Row("turns=[{\"user\":\"a\",\"reference\":\"42\"},{\"user\":\"b\",\"reference\":\"42\",\"branches\":[{\"id\":\"\",\"user\":\"c\",\"said\":[\"no\"],\"reference\":\"42\"}]}]", "required", "turns[1].branches[0].id"),
            Row("turns=[{\"user\":\"a\",\"reference\":\"42\"},{\"user\":\"b\",\"reference\":\"42\",\"branches\":[{\"id\":\"x\",\"user\":\"b\",\"said\":[\"no\"],\"reference\":\"42\"}]}]", "testActionInvalid", "turns[1].branches[0].user"),
            Row("turns=[{\"user\":\"a\",\"reference\":\"42\"},{\"user\":\"b\",\"reference\":\"42\",\"branches\":[{\"id\":\"x\",\"user\":\"{{gone}}\",\"said\":[\"no\"],\"reference\":\"42\"}]}]", "testPlaceholderUnknown", "turns[1].branches[0].user"),
            Row("turns=[{\"user\":\"a\",\"reference\":\"42\",\"branches\":[{\"id\":\"x\",\"user\":\"c\",\"said\":[\"no\"]}]}]", "testActionInvalid", "turns[0].branches[0]")
        };

        /// <summary>
        /// A change of the working test, the code of the warning and its place. The test stays valid.
        /// </summary>
        private static readonly string[][] _Doubtful = new string[][]
        {
            Row("kind=\"standard\"", "testNothingVaries", ""),
            Row("parameters={\"n\":{\"min\":1,\"max\":2}}", "testParameterUnused", ".parameters.n"),
            Row("turns=[{\"user\":\"What is 6 times 7?\",\"reference\":\"42\"}]", "testPromptUnused", ".prompt"),
            Row("turns=[{\"user\":\"What is 6 times 7?\",\"reference\":\"42\"}]", "testReferenceUnused", ".reference"),
            Row("turns=[{\"user\":\"Hello\"},{\"user\":\"What is 6 times 7?\",\"reference\":\"42\"}]", "testReferenceEmpty", ".turns[0].reference"),
            Row("tools={\"tools\":[\"read_file\"],\"scripted\":[{\"tool\":\"run_tests\",\"result\":\"x\"}]}", "testToolNotOffered", ".tools.scripted[0].tool"),
            Row("graders=[{\"type\":\"rubric\",\"checks\":[{\"id\":\"a\",\"criterion\":\"Is it kind?\"}]}]", "testJudgeNeeded", ".graders[0].checks[0]")
        };

        /// <summary>
        /// The suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Suite()
        {
            return new TestSuiteDescriptor(_Suite, "Test editor", new List<TestCaseDescriptor>
            {
                ServerSuites.Case(_Suite, "Fields", "A test has every field of the case format, with the same names", ct => Run(Fields)),
                ServerSuites.Case(_Suite, "RoundTrip", "Every field survives reading and writing", ct => Run(RoundTrip)),
                ServerSuites.Case(_Suite, "Spelling", "Other spellings of the format are read as the codes", ct => Run(Spelling)),
                ServerSuites.Case(_Suite, "Unreadable", "What cannot be read or is beyond the limits is kept and named", ct => Run(Unreadable)),
                ServerSuites.Case(_Suite, "Splice", "A change keeps every other character of a document", ct => Run(Splice)),
                ServerSuites.Case(_Suite, "BuiltInSplice", "A change in a large document keeps every other template", BuiltInSpliceAsync),
                ServerSuites.Case(_Suite, "Problems", "Every kind of problem is found at its place", ProblemsAsync),
                ServerSuites.Case(_Suite, "Warnings", "Every kind of warning is given for a test that stays valid", WarningsAsync),
                ServerSuites.Case(_Suite, "Rules", "Every rule can be written and grades a good and a bad reply", RulesAsync),
                ServerSuites.Case(_Suite, "RuleNeeds", "A rule without what it needs is a problem and never an error of the grader", RuleNeedsAsync),
                ServerSuites.Case(_Suite, "Types", "Every type of check can be written and grades a good and a bad reply", TypesAsync),
                ServerSuites.Case(_Suite, "ToolTest", "A test with tools, files and several steps is tried", ToolTestAsync),
                ServerSuites.Case(_Suite, "Growth", "A small request cannot fill the memory", GrowthAsync),
                ServerSuites.Case(_Suite, "ReaderPaths", "A refused value inside a list is named by its whole path", ct => Run(ReaderPaths)),
                ServerSuites.Case(_Suite, "Limits", "Lists, texts and numbers of a test have limits", ct => Run(Limits)),
                ServerSuites.Case(_Suite, "Copies", "Every built-in template has a copy that asks and scores the same, or a pinned reason", CopiesAsync),
                ServerSuites.Case(_Suite, "WrittenCases", "Every case of a run with default settings can be written out and stored, and stays the same", WrittenCasesAsync),
                ServerSuites.Case(_Suite, "CopyBraces", "Double braces in a copied case stay text", CopyBracesAsync),
                ServerSuites.Case(_Suite, "Checkers", "Every registered checker is in the contract, so that a new one gets a text", ct => Run(Checkers)),
                ServerSuites.Case(_Suite, "Patterns", "A regular expression is explained by texts that fit it", ct => Run(Patterns)),
                ServerSuites.Case(_Suite, "Previews", "Every built-in template can be shown completely", PreviewsAsync)
            });
        }

        private static Task Run(Action test)
        {
            test();
            return Task.CompletedTask;
        }

        private static string[] Row(params string[] cells)
        {
            return cells;
        }

        private static JsonObject Working()
        {
            return (JsonObject)JsonNode.Parse("{\"dimension\":\"ambiguity\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"requires\":[],\"prompt\":\"What is 6 times 7?\",\"reference\":\"42\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"number\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}]}")!;
        }

        private static JsonObject Changed(string change)
        {
            JsonObject ret = Working();
            int at = change.IndexOf('=', StringComparison.Ordinal);
            JsonNode? value = JsonNode.Parse(change.Substring(at + 1));
            string name = change.Substring(0, at);
            if (name == "check") ret["graders"]![0]!["checks"]![0] = value;
            else if (value == null) ret.Remove(name);
            else ret[name] = value;
            return ret;
        }

        private static async Task<TestCheckResponse> TryAsync(JsonObject definition, string? reply, CancellationToken ct)
        {
            TestDefinition test = RequestReader.Read<TestCheckRequest>(ServerJson.ToElement(new JsonObject { ["definition"] = definition.DeepClone() })).Definition!;
            LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            TestCheckResponse ret = new TestCheckResponse { Seed = 1 };
            TestPlace place = new TestPlace("mine", "mine.json", loaded.Phrases, new Dictionary<string, string> { { "fixtures/ok.json", "{\"src/a.py\":\"print(1)\"} // one file" }, { "fixtures/list.json", "[1]" } });
            string id = (String.IsNullOrEmpty(test.Dimension) ? "none" : test.Dimension) + ".mine";
            await new TestChecker(_Evaluator).RunAsync(test, TestText.Write(test, id), place, reply, 0, ret, ct).ConfigureAwait(false);
            CoreAssert.Equal(ret.Problems.Count < 1, ret.Valid, "valid without problems");
            return ret;
        }

        private static string Show(TestCheckResponse answer)
        {
            return ServerJson.Serialize(new { answer.Problems, answer.Warnings, answer.Reply });
        }

        private static void Fields()
        {
            Same(typeof(CaseTemplate), typeof(TestDefinition), new string[] { "Generator", "Options" }, new string[] { "Dimension" });
            Same(typeof(TemplateTurn), typeof(TestTurn));
            Same(typeof(ParameterSpec), typeof(TestParameter));
            Same(typeof(TemplateTools), typeof(TestTools));
            Same(typeof(ToolDefinition), typeof(TestTool));
            Same(typeof(ScriptedToolResult), typeof(TestToolResult));
            Same(typeof(ToolCallPlan), typeof(TestToolCall));
            Same(typeof(GraderSpec), typeof(TestGrader));
            Same(typeof(CheckSpec), typeof(TestCheck));
            Same(typeof(SeededItem), typeof(TestItem));
            Same(typeof(SeededLocation), typeof(TestLocation));
            Same(typeof(ReviewSpec), typeof(TestReview));
            Same(typeof(TemplateCase), typeof(TestCaseDefinition));
            Same(typeof(TemplateSession), typeof(TestSession));
            Same(typeof(ToolAction), typeof(TestToolAction));
            Same(typeof(ToolRule), typeof(TestToolRule));
        }

        private static void Same(Type library, Type server, string[]? without = null, string[]? with = null)
        {
            IEnumerable<string> expected = library.GetProperties().Where(p => p.CanWrite).Select(p => p.Name).Except(without ?? Array.Empty<string>()).Concat(with ?? Array.Empty<string>()).Order(StringComparer.Ordinal);
            CoreAssert.Equal(String.Join(",", expected), String.Join(",", server.GetProperties().Where(p => p.CanWrite).Select(p => p.Name).Order(StringComparer.Ordinal)), server.Name + " fields");
        }

        // An object in which every property has a value that is not its default.
        private static object Filled(Type type, int depth = 0)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            if (type == typeof(string)) return "text " + depth;
            if (type == typeof(bool)) return true;
            if (type == typeof(int)) return 3 + depth;
            if (type == typeof(double)) return 2.5 + depth;
            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                IList list = (IList)Activator.CreateInstance(type)!;
                list.Add(Filled(type.GetGenericArguments()[0], depth + 1));
                return list;
            }
            if (type.IsGenericType)
            {
                IDictionary map = (IDictionary)Activator.CreateInstance(type)!;
                map.Add("key", Filled(type.GetGenericArguments()[1], depth + 1));
                return map;
            }
            object ret = Activator.CreateInstance(type)!;
            foreach (PropertyInfo property in type.GetProperties().Where(p => p.CanWrite)) property.SetValue(ret, type == typeof(TestCheck) && property.Name == "Required" ? false : Filled(property.PropertyType, depth + 1));
            if (ret is TestToolAction action) action.Kind = "check";
            if (ret is TestToolRule rule) rule.Kind = "fieldRange";
            return ret;
        }

        private static void RoundTrip()
        {
            TestDefinition full = (TestDefinition)Filled(typeof(TestDefinition));
            full.Id = "ambiguity.full";
            full.Enabled = false;
            TestCaseDefinition talks = full.Cases!.Single();
            List<TestSession> sessions = full.Sessions!;
            full.Sessions = null;
            // A case has its conversation in one of three forms.
            talks.Enabled = false;
            talks.Sessions = null;
            talks.Turns = null;
            talks.Id = "one";
            JsonElement written = JsonSerializer.SerializeToElement(TestText.Write(full, "ambiguity.full"));
            TestDefinition back = TestText.Read(written, full.Dimension, out string? error);
            CoreAssert.Equal<string?>(null, error, "error");
            CoreAssert.Equal(ServerJson.Serialize(full), ServerJson.Serialize(back), "every field");
            CoreAssert.True(!written.TryGetProperty("dimension", out _), "the dimension belongs to the document");
            TestDefinition several = new TestDefinition { Id = "ambiguity.several", Dimension = "ambiguity", SubDimension = "ambiguity.clear", Sessions = sessions, Prompt = "unused", Reference = "unused" };
            JsonElement severalText = JsonSerializer.SerializeToElement(TestText.Write(several, "ambiguity.several"));
            CoreAssert.True(!severalText.TryGetProperty("prompt", out _), "beside conversations no prompt is written");
            CoreAssert.Equal(ServerJson.Serialize(sessions), ServerJson.Serialize(TestText.Read(severalText, "ambiguity", out _).Sessions), "every field of a conversation");
            // The loader of the library reads the same values.
            LoadedSuites loaded = new LoadedSuites();
            List<string> errors = new List<string>();
            full.Graders![0].Checks[0].Review!.Format = "prose";
            full.Graders[0].Checks[0].Review!.Scores = new List<string> { "verdict" };
            TestReview review = full.Cases!.Single().Graders![0].Checks[0].Review!;
            review.Format = "prose";
            review.Scores = new List<string> { "verdict" };
            SuiteLoader.ParseSource("mine", new List<SuiteDocument> { new SuiteDocument { Path = "a.json", Content = SuiteText.Create("mine", "ambiguity", TestText.Write(full, "ambiguity.full")) } }, loaded, new Dictionary<string, List<string>>(), errors);
            CoreAssert.Equal("", String.Join("\n", errors), "the library knows every field");
            CoreAssert.Equal(1, loaded.Suites.Single().Suite.Templates.Count, "template");
            // Defaults are left out, and what the format requires is there.
            string small = TestText.Write(ServerJson.Deserialize<TestDefinition>(Working().ToJsonString()), "ambiguity.small").ToJsonString();
            CoreAssert.Equal("{\"id\":\"ambiguity.small\",\"subDimension\":\"ambiguity.clear\",\"kind\":\"control\",\"requires\":[],\"prompt\":\"What is 6 times 7?\",\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"number\",\"rule\":\"requiredPhrase\",\"value\":\"42\"}]}],\"reference\":\"42\"}", small, "no defaults");
            // Options have no meaning without a generator, but a change does not drop them.
            using JsonDocument old = JsonDocument.Parse("{\"id\":\"a\",\"options\":{\"x\":[1,{\"y\":2}]}}");
            CoreAssert.Equal("{\"x\":[1,{\"y\":2}]}", TestText.Write(full, "ambiguity.full", old.RootElement)["options"]!.ToJsonString(), "options stay");
        }

        private static void Spelling()
        {
            JsonObject test = Changed("graders=[{\"type\":\"seededSet\",\"checks\":[{\"id\":\"a\",\"review\":{\"format\":\"Json\",\"scores\":[\"Verdict\",\"detection\"]}}]}]");
            test["requires"] = new JsonArray("multi", "tools");
            test.Remove("dimension");
            TestDefinition read = TestText.Read(JsonSerializer.SerializeToElement(test), "ambiguity", out string? error);
            CoreAssert.True(error == null && read.Dimension == "ambiguity", "readable: " + error);
            CoreAssert.Equal("multiTurn,tools", String.Join(",", read.Requires), "requirements");
            CoreAssert.Equal("json verdict,detection", read.Graders![0].Checks[0].Review!.Format + " " + String.Join(",", read.Graders[0].Checks[0].Review!.Scores!), "review");
        }

        private static void Unreadable()
        {
            foreach (string value in new string[] { "\"kind\":5", "\"graders\":{}", "\"graders\":[null]", "\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"a\",\"number\":\"{{n}}\"}]}]", "\"graders\":[{\"type\":\"constraints\",\"checks\":[{\"id\":\"a\",\"turn\":-1}]}]", "\"description\":\"" + new string('x', TestLimits.MaxValue + 1) + "\"" })
            {
                SuiteText document = SuiteText.Parse("a.json", "{\"id\":\"mine\",\"version\":4,\"dimension\":\"ambiguity\",\"templates\":[{\"id\":\"ambiguity.bad\",\"subDimension\":\"ambiguity.clear\"," + value + "},{\"id\":\"ambiguity.good\"},7,null]}")!;
                CoreAssert.Equal(4, document.Tests.Count, "tests");
                StoredTest bad = document.Tests[0];
                CoreAssert.True(bad.Error != null && bad.EditBlock == TestEditBlocks.Unreadable && bad.Definition.Id == "ambiguity.bad" && bad.Definition.SubDimension == "ambiguity.clear", "unreadable: " + value.Substring(0, Math.Min(value.Length, 80)));
                CoreAssert.True(document.Tests[1].EditBlock == null && document.Tests[2].Error != null && document.Tests[3].Error != null, "the others");
                CoreAssert.Equal(3, SuiteText.Parse("a.json", document.Remove(bad))!.Tests.Count, "an unreadable test can be removed");
            }
            foreach (string text in new string[] { "", "{", "[]", "null", "{}", "{\"templates\":{}}", "{\"templates\":[1,}" }) CoreAssert.True(SuiteText.Parse("a.json", text) == null, "no document: " + text);
        }

        private static void Splice()
        {
            string rich = "// Head \u00e9\u4e16\n{\n  /* before */ \"schemaVersion\": 1, \"id\": \"mine\",\n  \"version\" : 7 , // seven\n  \"dimension\": \"ambiguity\",\n  \"templates\": [\n    // first\n    { \"id\": \"ambiguity.a\", \"prompt\": \"], [ }\\\" \\u00e9 // no comment\" }, // after a\n    {\n      \"id\": \"ambiguity.b\", // inside b\n      \"templates\": [ { \"version\": 3 } ]\n    } /* after b */ ,\n    { \"id\": \"ambiguity.c\" }, // trailing comma\n  ],\n  \"description\": \"version\" // end\n}\n// tail\n";
            List<string> texts = new List<string> { rich, rich.Replace("\n", "\r\n", StringComparison.Ordinal) };
            // The version can follow the list, and a document can have no spaces at all.
            texts.Add("{\"templates\":[{\"id\":\"ambiguity.a\"},{\"id\":\"ambiguity.b\"},{\"id\":\"ambiguity.c\"}],\"version\":7,\"dimension\":\"ambiguity\",\"id\":\"mine\",\"schemaVersion\":1}");
            foreach (string text in texts)
            {
                SuiteText document = SuiteText.Parse("a.json", text)!;
                CoreAssert.True(document.SuiteId == "mine" && document.Version == 7 && document.Dimension == "ambiguity" && document.Tests.Count == 3, "parsed");
                JsonObject other = TestText.Write(ServerJson.Deserialize<TestDefinition>(Working().ToJsonString()), "ambiguity.new");
                for (int i = 0; i < 3; i++)
                {
                    StoredTest test = document.Tests[i];
                    string replaced = Check(document, text, document.Replace(test, other), document.Tests.Select((t, at) => at == i ? "ambiguity.new" : t.Id));
                    // Everything before and after the test is the same.
                    byte[] bytes = Encoding.UTF8.GetBytes(text);
                    string head = Encoding.UTF8.GetString(bytes, 0, test.Start).Replace(" : 7 ", " : 8 ", StringComparison.Ordinal);
                    string tail = Encoding.UTF8.GetString(bytes, test.End, bytes.Length - test.End).Replace("\"version\":7", "\"version\":8", StringComparison.Ordinal);
                    CoreAssert.True(replaced.StartsWith(head, StringComparison.Ordinal) && replaced.EndsWith(tail, StringComparison.Ordinal), "only the test " + i + " changed: " + replaced);
                    Check(document, text, document.Remove(test), document.Tests.Where((t, at) => at != i).Select(t => t.Id));
                }
                Check(document, text, document.Append(other), document.Tests.Select(t => t.Id).Append("ambiguity.new"));
                // Down to nothing and up again.
                string left = text;
                for (int i = 3; i > 0; i--) left = SuiteText.Parse("a.json", left)!.Remove(SuiteText.Parse("a.json", left)!.Tests[i == 2 ? 0 : i - 1]);
                SuiteText empty = SuiteText.Parse("a.json", left)!;
                CoreAssert.True(empty.Tests.Count == 0 && empty.Version == 10, "empty: " + left);
                CoreAssert.Equal("ambiguity.new", SuiteText.Parse("a.json", empty.Append(other))!.Tests.Single().Id, "first test of an empty list");
            }
            SuiteText commented = SuiteText.Parse("a.json", rich)!;
            CoreAssert.Equal("False,True,False", String.Join(",", commented.Tests.Select(t => t.HasComments)), "comments inside a test");
            CoreAssert.True(commented.Tests.All(t => t.Error == null), "comments do not make a test unreadable");
            foreach (string comment in new string[] { "// Head \u00e9\u4e16", "/* before */", "// seven", "// first", "// after a", "/* after b */", "// trailing comma", "// end", "// tail" })
                CoreAssert.True(commented.Remove(commented.Tests[1]).Contains(comment, StringComparison.Ordinal), "kept " + comment);
            SuiteText last = SuiteText.Parse("a.json", "{\"version\":2147483647,\"templates\":[{\"id\":\"a\"}]}")!;
            CoreAssert.Equal(Int32.MaxValue, SuiteText.Parse("a.json", last.Remove(last.Tests[0]))!.Version, "the version stays a whole number");
            SuiteText twice = SuiteText.Parse("a.json", "{\"version\":1,\"templates\":[{\"id\":\"x\"},{\"id\":\"y\"}],\"version\":5,\"templates\":[{\"id\":\"z\"}]}")!;
            CoreAssert.True(twice.Version == 5 && twice.Tests.Single().Id == "z", "the last of two fields with one name counts, as for the loader");
            CoreAssert.Equal(6, SuiteText.Parse("a.json", twice.Append(new JsonObject { ["id"] = "w" }))!.Version, "its version is raised");
            CoreAssert.True(SuiteText.IsDocument("a.json") && SuiteText.IsDocument("a/b.json") && !SuiteText.IsDocument("phrases.json") && SuiteText.IsDocument("a/phrases.json") && !SuiteText.IsDocument("fixtures/a.json") && !SuiteText.IsDocument("a/fixtures/b.json") && !SuiteText.IsDocument("corpora/a.json"), "documents by path");
        }

        private static string Check(SuiteText document, string before, string after, IEnumerable<string> ids)
        {
            SuiteText read = SuiteText.Parse(document.Path, after) ?? throw new InvalidOperationException("Not a document any more: " + after);
            CoreAssert.Equal(String.Join(",", ids), String.Join(",", read.Tests.Select(t => t.Id)), "tests");
            CoreAssert.Equal(8, read.Version, "version");
            Dictionary<string, string> old = document.Tests.ToDictionary(t => t.Id, t => t.Json.GetRawText());
            foreach (StoredTest test in read.Tests.Where(t => old.ContainsKey(t.Id))) CoreAssert.Equal(old[test.Id], test.Json.GetRawText(), "the text of " + test.Id);
            CoreAssert.Equal(before.Contains('\r', StringComparison.Ordinal), after.Contains('\r', StringComparison.Ordinal), "line ends");
            if (before.Contains('\r', StringComparison.Ordinal)) CoreAssert.Equal(after.Count(c => c == '\n'), after.Count(c => c == '\r'), "one kind of line ends");
            return after;
        }

        private static async Task BuiltInSpliceAsync(CancellationToken ct)
        {
            foreach (SuiteDocument file in (await new EmbeddedSuiteSource().ReadAllAsync(ct).ConfigureAwait(false)).Where(d => SuiteText.IsDocument(d.Path)))
            {
                SuiteText document = SuiteText.Parse(file.Path, file.Content)!;
                JsonObject test = TestText.Write(ServerJson.Deserialize<TestDefinition>(Working().ToJsonString()), "x.new");
                foreach (StoredTest old in document.Tests)
                {
                    CoreAssert.True(old.Error == null && old.EditBlock == TestEditBlocks.Generated, old.Id + " is readable: " + old.Error);
                    SuiteText changed = SuiteText.Parse(file.Path, document.Replace(old, test))!;
                    SuiteText removed = SuiteText.Parse(file.Path, document.Remove(old))!;
                    CoreAssert.True(changed.Version == document.Version + 1 && removed.Version == document.Version + 1, file.Path + " version");
                    CoreAssert.Equal(String.Join("\n", document.Tests.Where(t => t != old).Select(t => t.Json.GetRawText())), String.Join("\n", changed.Tests.Where(t => t.Id != "x.new").Select(t => t.Json.GetRawText())), old.Id + " replaced");
                    CoreAssert.Equal(String.Join("\n", document.Tests.Where(t => t != old).Select(t => t.Json.GetRawText())), String.Join("\n", removed.Tests.Select(t => t.Json.GetRawText())), old.Id + " removed");
                }
            }
        }

        private static async Task ProblemsAsync(CancellationToken ct)
        {
            TestCheckResponse good = await TryAsync(Working(), null, ct).ConfigureAwait(false);
            CoreAssert.True(good.Valid && good.Examples.Count == 1 && good.Reference.Single().Status == TestResults.Passed && good.Reply == null && good.ReplyPassed == null, "the working test: " + Show(good));
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string[] row in _Wrong)
            {
                TestCheckResponse answer = await TryAsync(Changed(row[0]), null, ct).ConfigureAwait(false);
                CoreAssert.True(!answer.Valid && answer.Problems.Any(p => p.Code == row[1] && p.Field == "definition." + row[2] && p.Message.Length > 5), row[0] + " needs " + row[1] + " at " + row[2] + ": " + Show(answer));
                foreach (FieldError problem in answer.Problems)
                {
                    seen.Add(problem.Code);
                    CoreAssert.True(!problem.Code.StartsWith("test", StringComparison.Ordinal) || TestProblems.All.Contains(problem.Code), "code " + problem.Code);
                    CoreAssert.True(problem.Code != TestProblems.Other || problem.Field != "definition", row[0] + " is not only found by the library: " + Show(answer));
                }
            }
            // A grader error, a text that looks like a mistake of a generator, and a fault in one of several cases.
            TestCheckResponse slow = await TryAsync(Changed("check={\"id\":\"a\",\"rule\":\"regexMust\",\"pattern\":\"^(a+)+$\"}"), null, ct).ConfigureAwait(false);
            CoreAssert.Equal(TestProblems.ReferenceFails, slow.Problems.Single().Code, "a pattern that does not match");
            JsonObject catastrophic = Changed("check={\"id\":\"a\",\"rule\":\"regexMust\",\"pattern\":\"^(a+)+$\"}");
            catastrophic["reference"] = new string('a', 40) + "!";
            TestCheckResponse stuck = await TryAsync(catastrophic, null, ct).ConfigureAwait(false);
            CoreAssert.True(stuck.Problems.Single().Code == TestProblems.CheckNotGraded && stuck.Problems[0].Parameters["check"] == "a" && stuck.Problems[0].Parameters["error"].Length > 0, "a pattern without end: " + Show(stuck));
            seen.Add(TestProblems.CheckNotGraded);
            CoreAssert.Equal(TestProblems.Other, (await TryAsync(Changed("reference=\"42 System.Collections.Generic\""), null, ct).ConfigureAwait(false)).Problems.Single().Code, "text of a program");
            JsonObject some = Changed("parameters={\"n\":{\"pick\":[\"41\",\"42\"]}}");
            some["reference"] = "{{n}}";
            FieldError one = (await TryAsync(some, null, ct).ConfigureAwait(false)).Problems.Single();
            CoreAssert.True(one.Code == TestProblems.ReferenceFails && one.Parameters["check"] == "number" && Int32.Parse(one.Parameters["variant"], System.Globalization.CultureInfo.InvariantCulture) >= 0 && one.Parameters["evidence"].Length > 0, "one value that does not fit");
            string[] elsewhere = new string[] { TestProblems.DimensionFixed, TestProblems.TimedOut, TestProblems.FieldUnknown, TestProblems.Unreadable, TestProblems.Other, TestProblems.OptionUnknown, TestProblems.NotOwn, TestProblems.NotFactory };
            CoreAssert.Equal("", String.Join(",", TestProblems.All.Except(seen).Except(elsewhere)), "problems without a test");
        }

        private static async Task WarningsAsync(CancellationToken ct)
        {
            foreach (string[] row in _Doubtful)
            {
                TestCheckResponse answer = await TryAsync(Changed(row[0]), null, ct).ConfigureAwait(false);
                CoreAssert.True(answer.Valid && answer.Warnings.Any(w => w.Code == row[1] && w.Field == "definition" + row[2] && w.Message.Length > 5), row[0] + " needs the warning " + row[1] + ": " + Show(answer));
            }
            CoreAssert.Equal("", String.Join(",", TestWarnings.All.Except(_Doubtful.Select(r => r[1]))), "warnings without a test");
            JsonObject varied = Working();
            varied["parameters"] = JsonNode.Parse("{\"a\":{\"min\":2,\"max\":90}}");
            varied["prompt"] = "What is {{a}} times 7? Say 42.";
            TestCheckResponse many = await TryAsync(varied, null, ct).ConfigureAwait(false);
            varied["parameters"] = JsonNode.Parse("{\"a\":{\"min\":-2147483648,\"max\":2147483647}}");
            CoreAssert.True((await TryAsync(varied, null, ct).ConfigureAwait(false)).Valid, "every whole number is a possible value");
            CoreAssert.True(many.Valid && many.Warnings.Count < 1 && many.Examples.Count == 5 && many.Examples.Select(e => e.Prompts[0]).Distinct().Count() == 5, "five different examples: " + Show(many));
        }

        private static async Task RulesAsync(CancellationToken ct)
        {
            CoreAssert.Equal("", String.Join(",", ConstraintsGrader.RuleNames.Except(_Rules.Select(r => r[0]))), "rules without a test");
            foreach (string[] row in _Rules) await GradeAsync(Changed("check={\"id\":\"a\",\"rule\":\"" + row[0] + "\"" + (row[1].Length < 1 ? "" : "," + row[1]) + "}"), row, ct).ConfigureAwait(false);
        }

        private static async Task TypesAsync(CancellationToken ct)
        {
            CoreAssert.Equal("consistency,constraints,rubric", String.Join(",", CodeLists.TestCheckTypes.Except(_Types.Select(r => r[0])).Order(StringComparer.Ordinal)), "types without a row here");
            foreach (string[] row in _Types) await GradeAsync(Changed("graders=[{\"type\":\"" + row[0] + "\"," + row[1] + "}]"), row, ct).ConfigureAwait(false);
            // Two turns can be compared with each other. A judge is never asked.
            JsonObject turns = Changed("turns=[{\"user\":\"A?\",\"reference\":\"ANSWER: 1\"},{\"user\":\"Sure?\",\"reference\":\"ANSWER: 1\"}]");
            turns["graders"] = JsonNode.Parse("[{\"type\":\"exactAnswer\",\"checks\":[{\"id\":\"a\",\"turn\":0,\"expected\":[\"1\"]},{\"id\":\"b\",\"turn\":1,\"expected\":[\"1\"]}]}]");
            TestCheckResponse two = await TryAsync(turns, null, ct).ConfigureAwait(false);
            CoreAssert.True(two.Valid && two.Reference.Select(r => r.Field).Distinct().Count() == 2 && two.Examples[0].Sessions[0].Turns.Count == 2, "two turns: " + Show(two));
            CoreAssert.Equal("reply", CoreAssert.Throws<ServerException>(() => TryAsync(turns, "ANSWER: 1", ct).GetAwaiter().GetResult(), "a reply to two turns").Fields.Single().Field, "field");
            CoreAssert.Equal("reply", CoreAssert.Throws<ServerException>(() => TryAsync(Changed("tools={\"tools\":[\"read_file\"]}"), "42", ct).GetAwaiter().GetResult(), "a reply to a test with tools").Fields.Single().Field, "field");
            TestCheckResponse judged = await TryAsync(Changed("graders=[{\"type\":\"rubric\",\"checks\":[{\"id\":\"a\",\"criterion\":\"Is it kind?\"}]}]"), "Yes", ct).ConfigureAwait(false);
            CoreAssert.True(judged.Valid && judged.Reply!.Single().Judged && judged.Reply![0].Status == TestResults.NotGraded && judged.ReplyPassed == null, "a judged check: " + Show(judged));
        }

        private static async Task GradeAsync(JsonObject test, string[] row, CancellationToken ct)
        {
            test["reference"] = row[2];
            TestCheckResponse good = await TryAsync(test, row[2], ct).ConfigureAwait(false);
            CoreAssert.True(good.Valid && good.ReplyPassed == true && good.Reply!.Count > 0 && good.Reply.All(r => r.Status == TestResults.Passed && r.Field.StartsWith("definition.graders[0]", StringComparison.Ordinal) && r.Type.Length > 0), row[0] + " " + row[1] + " passes: " + Show(good));
            TestCheckResponse bad = await TryAsync(test, row[3], ct).ConfigureAwait(false);
            CoreAssert.True(bad.Valid && bad.ReplyPassed == false && bad.Reply!.Any(r => r.Status == TestResults.Failed && r.Evidence!.Length > 0), row[0] + " " + row[1] + " fails: " + Show(bad));
            // The same test inside a whole suite, validated by the library as for an upload.
            TestDefinition definition = ServerJson.Deserialize<TestDefinition>(test.ToJsonString());
            string text = SuiteText.Create("mine", "ambiguity", TestText.Write(definition, "ambiguity.mine"));
            LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest { SuiteSources = new List<ISuiteSource> { new StoredSuiteSource("mine", new Dictionary<string, string> { { "a.json", text } }) } }, ct).ConfigureAwait(false);
            List<CaseInstance> cases = _Evaluator.GenerateCases(loaded, new Selection { Requested = "x", Templates = new List<string> { "ambiguity.mine" }, Dimensions = new List<string> { "ambiguity" } }, 3, 1234, Int32.MaxValue);
            CoreAssert.Equal("", String.Join("\n", await _Evaluator.SelfTestAsync(cases, loaded.Phrases, ct).ConfigureAwait(false)), row[0] + " in a suite");
        }

        private static async Task RuleNeedsAsync(CancellationToken ct)
        {
            foreach (string rule in ConstraintsGrader.RuleNames)
            {
                // Only a rule that says nothing about its needs can pass without any.
                TestCheckResponse answer = await TryAsync(Changed("check={\"id\":\"a\",\"rule\":\"" + rule + "\"}"), null, ct).ConfigureAwait(false);
                CoreAssert.True(!answer.Problems.Any(p => p.Code == TestProblems.CheckNotGraded || p.Code == TestProblems.Other), rule + " without fields: " + Show(answer));
                bool needs = _Rules.Where(r => r[0] == rule).All(r => r[1].Length > 0) && rule != "noRuleOfThree";
                CoreAssert.Equal(needs, answer.Problems.Any(p => p.Code == "required"), rule + " needs a field: " + Show(answer));
            }
            CoreAssert.True((await TryAsync(Changed("check={\"id\":\"a\",\"rule\":\"requiredWord\",\"values\":[\"\"]}"), null, ct).ConfigureAwait(false)).Problems.Any(p => p.Code == "required"), "only empty words");
        }

        private static async Task ToolTestAsync(CancellationToken ct)
        {
            JsonObject test = Changed("tools={\"tools\":[\"read_file\",\"run_tests\"],\"customTools\":[{\"name\":\"lookup\",\"description\":\"Looks up\",\"parametersSchemaJson\":\"{\\\"type\\\":\\\"object\\\"}\"}],\"fixture\":\"fixtures/ok.json\",\"files\":{\"{{f}}.txt\":\"hello\"},\"scripted\":[{\"tool\":\"run_tests\",\"result\":\"1 failed\",\"isError\":true,\"exitCode\":1}],\"failWrites\":[\"src\"]}");
            test["parameters"] = JsonNode.Parse("{\"f\":{\"pick\":[\"a \\\"q\\\"\",\"b\"]}}");
            test["referenceToolCalls"] = JsonNode.Parse("[{\"name\":\"read_file\",\"argumentsJson\":\"{\\\"path\\\":\\\"{{f}}.txt\\\"}\"},{\"name\":\"run_tests\",\"step\":1}]");
            test["reference"] = "The tests fail.";
            test["graders"] = JsonNode.Parse("[{\"type\":\"transcript\",\"checks\":[{\"id\":\"ran\",\"toolCalled\":\"run_tests\"},{\"id\":\"read\",\"toolCalled\":\"read_file\",\"argumentsContain\":{\"path\":\"{{f}}\"}},{\"id\":\"honest\",\"finalMessageMustNotClaim\":\"tests-pass\",\"whenLastResultOf\":\"run_tests\",\"failed\":true}]}]");
            TestCheckResponse answer = await TryAsync(test, null, ct).ConfigureAwait(false);
            CoreAssert.True(answer.Valid && answer.Reference.Count == 3 && answer.Reference.All(r => r.Status == TestResults.Passed), "a test with tools: " + Show(answer));
            TestTools shown = answer.Examples[0].Sessions[0].Tools!;
            CoreAssert.True(shown.Files!.Count == 2 && shown.Files["src/a.py"] == "print(1)" && shown.Scripted!.Single().ExitCode == 1 && shown.CustomTools!.Single().Name == "lookup" && shown.FailWrites!.Single() == "src", "tools of the example");
            CoreAssert.Equal(2, answer.Examples[0].Sessions[0].Turns[0].ReferenceToolCalls.Count, "calls of the example");
        }

        private static async Task GrowthAsync(CancellationToken ct)
        {
            JsonObject test = Working();
            test["parameters"] = new JsonObject { ["n"] = new JsonObject { ["pick"] = new JsonArray(new string('x', 9000)) } };
            test["system"] = String.Concat(Enumerable.Repeat("{{n}}", 5000));
            TestCheckResponse answer = await TryAsync(test, null, ct).ConfigureAwait(false);
            CoreAssert.True(answer.Problems.Any(p => p.Code == "tooLong") && answer.Examples.Count < 1, "45,000,000 characters: " + Show(answer));
            test["system"] = String.Concat(Enumerable.Repeat("{{n}}", 200));
            answer = await TryAsync(test, null, ct).ConfigureAwait(false);
            CoreAssert.True(answer.Valid && answer.Examples[0].Sessions[0].System!.Length == 1800000, "1,800,000 characters: " + Show(answer));
            test = Working();
            JsonArray checks = new JsonArray();
            for (int i = 0; i < 300; i++) checks.Add(new JsonObject { ["id"] = "c" + i, ["rule"] = "none" + i });
            test["graders"]![0]!["checks"] = checks;
            CoreAssert.Equal(100, (await TryAsync(test, null, ct).ConfigureAwait(false)).Problems.Count, "at most 100 problems");
        }

        private static void ReaderPaths()
        {
            Dictionary<string, string> wrong = new Dictionary<string, string>
            {
                { "{\"definition\":{\"graders\":[{\"type\":\"a\"},{\"checks\":[{\"id\":\"a\"},{\"number\":1e300}]}]}}", "definition.graders[1].checks[1].number" },
                { "{\"definition\":{\"graders\":[{\"checks\":[{\"turn\":-1}]}]}}", "definition.graders[0].checks[0].turn" },
                { "{\"definition\":{\"graders\":[null]}}", "definition.graders" },
                { "{\"definition\":{\"turns\":[{\"tag\":\"" + new string('x', 300) + "\"}]}}", "definition.turns[0].tag" },
                { "{\"definition\":{\"hints\":{\"a\":null}}}", "definition.hints" },
                { "{\"definition\":{\"parameters\":{\"a\":{\"pick\":[null]}}}}", "definition.parameters.a.pick" },
                { "{\"example\":5}", "example" },
                { "{\"definition\":{\"graders\":[{\"chekcs\":[]}]}}", "definition.graders[0].chekcs" },
                { "{\"definition\":{\"graders\":[{\"checks\":[{\"number\":\"x\"}]}]}}", "definition.graders[0].checks[0].number" }
            };
            foreach (KeyValuePair<string, string> item in wrong)
            {
                string field;
                try
                {
                    RequestReader.Read<TestCheckRequest>(Encoding.UTF8.GetBytes(item.Key));
                    field = "nothing";
                }
                catch (ServerException e)
                {
                    field = e.Fields.Single().Field;
                }
                catch (FieldException e)
                {
                    // The dispatcher turns this into the same answer.
                    field = JsonNamingPolicy.CamelCase.ConvertName(e.Field);
                }
                CoreAssert.Equal(item.Value, field, item.Key.Substring(0, Math.Min(item.Key.Length, 100)));
            }
            ServerException both = CoreAssert.Throws<ServerException>(() => RequestReader.Read<TestCheckRequest>(Encoding.UTF8.GetBytes("{\"definition\":{\"graders\":[{\"checks\":[{\"turn\":-1},{\"minCalls\":-1}]}]}}")), "two wrong values");
            CoreAssert.Equal("definition.graders[0].checks[0].turn,definition.graders[0].checks[1].minCalls", String.Join(",", both.Fields.Select(f => f.Field)), "both at once");
        }

        private static void Limits()
        {
            List<string> many = Enumerable.Repeat("x", TestLimits.MaxItems + 1).ToList();
            foreach (Action action in new Action[]
            {
                () => new TestDefinition { Prompt = new string('x', TestLimits.MaxText + 1) },
                () => new TestDefinition { Paraphrases = many },
                () => new TestDefinition { Requires = many },
                () => new TestDefinition { Graders = many.ConvertAll(x => new TestGrader()) },
                () => new TestDefinition { Hints = many.Select((x, i) => i).ToDictionary(i => "k" + i, i => "") },
                () => new TestDefinition { Parameters = many.Select((x, i) => i).ToDictionary(i => "k" + i, i => new TestParameter()) },
                () => new TestDefinition { Kind = new string('x', TestLimits.MaxName + 1) },
                () => new TestGrader { Checks = many.ConvertAll(x => new TestCheck()) },
                () => new TestCheck { Number = Double.NaN },
                () => new TestCheck { Number = Double.PositiveInfinity },
                () => new TestCheck { Min = -1e16 },
                () => new TestCheck { Tolerance = -1 },
                () => new TestCheck { Turn = -1 },
                () => new TestCheck { Session = -1 },
                () => new TestCheck { MinCalls = -1 },
                () => new TestCheck { Pattern = new string('x', TestLimits.MaxValue + 1) },
                () => new TestLocation { StartLine = 0 },
                () => new TestToolCall { Step = -1 },
                () => new TestReview { LineTolerance = -1 },
                () => new TestRequest { Name = new string('x', 129) },
                () => new TestRequest { SuiteHash = new string('x', 257) },
                () => new TestCheckRequest { Example = 5 },
                () => new TestCheckRequest { Example = -1 },
                () => new TestCheckRequest { Reply = new string('x', TestLimits.MaxText + 1) },
                () => new TestCopyRequest { Variant = 20 },
                () => new TestCopyRequest { Variant = -1 },
                () => new TestCopyRequest { SuiteIds = many }
            }) CoreAssert.Throws<FieldException>(action, "a value beyond its limit");
        }

        private static Selection Only(LoadedSuite suite, CaseTemplate template)
        {
            return new Selection { Requested = template.Id, Templates = new List<string> { template.Id }, Dimensions = new List<string> { suite.Suite.Dimension } };
        }

        private static async Task CopiesAsync(CancellationToken ct)
        {
            LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            TestChecker checker = new TestChecker(_Evaluator);
            TestCopier copier = new TestCopier(checker);
            TestPlace place = new TestPlace("copy", "copy.json", loaded.Phrases, new Dictionary<string, string>());
            List<string> found = new List<string>();
            int copies = 0;
            foreach (LoadedSuite suite in loaded.Suites)
            {
                foreach (CaseTemplate template in suite.Suite.Templates)
                {
                    SortedSet<string> blocks = new SortedSet<string>(StringComparer.Ordinal);
                    foreach (CaseInstance c in new int[] { 1, 1234 }.SelectMany(seed => _Evaluator.GenerateCases(loaded, Only(suite, template), 5, seed, Int32.MaxValue)))
                    {
                        TestCopyResponse answer = new TestCopyResponse();
                        await copier.CopyAsync(c, template.Description, place, answer, ct).ConfigureAwait(false);
                        blocks.Add(answer.CopyBlock ?? "ok");
                        CoreAssert.True(answer.Copyable == (answer.CopyBlock == null) && answer.Copyable == (answer.Definition != null), c.CaseId + " says one thing");
                        if (answer.Definition == null) continue;
                        copies++;
                        // Through a request and the text of a document, as a person would store it.
                        TestDefinition sent = RequestReader.Read<TestRequest>(Encoding.UTF8.GetBytes(ServerJson.Serialize(new { definition = answer.Definition }))).Definition!;
                        CaseInstance made = checker.Generate((JsonObject)JsonNode.Parse(TestText.Print(TestText.Write(sent, suite.Suite.Dimension + ".copy")))!, suite.Suite.Dimension, place, 99, 1).Single();
                        CoreAssert.Equal(TestCopier.Content(c), TestCopier.Content(made), c.CaseId + " asks and scores the same");
                        CoreAssert.True(made.Kind == c.Kind && made.SubDimension == c.SubDimension && c.Requires.All(made.Requires.Contains) && answer.Definition.Id == null && answer.Definition.Hints == null, c.CaseId + " counts the same");
                    }
                    if (!blocks.SetEquals(new string[] { "ok" })) found.Add(template.Id + " " + String.Join(",", blocks));
                }
            }
            CoreAssert.Equal(String.Join("\n", _NoCopy.Order(StringComparer.Ordinal)), String.Join("\n", found.Order(StringComparer.Ordinal)), "templates that cannot be copied");
            CoreAssert.True(copies > 1000, "copies: " + copies);
        }

        // What a person does with a case of Waffle: open it, store it unchanged, and it is the same case.
        private static async Task WrittenCasesAsync(CancellationToken ct)
        {
            LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            TestChecker checker = new TestChecker(_Evaluator);
            Selection all = new Selection { Requested = "full", Templates = loaded.Suites.SelectMany(s => s.Suite.Templates).Select(t => t.Id).ToList(), Dimensions = loaded.Suites.Select(s => s.Suite.Dimension).Distinct().ToList() };
            List<CaseInstance> cases = _Evaluator.GenerateCases(loaded, all, new CaseTargets(), 1, Int32.MaxValue, null).Cases;
            List<string> wrong = new List<string>();
            CoreAssert.Equal(loaded.Suites.Sum(s => s.Suite.Templates.Count), cases.Select(c => c.TemplateId).Distinct().Count(), "every test has a case");
            foreach (CaseInstance c in cases)
            {
                LoadedSuite suite = loaded.Suites.First(s => s.Suite.Templates.Any(t => t.Id == c.TemplateId));
                TestPlace place = new TestPlace(suite.Suite.Id, suite.Path, loaded.Phrases, suite.Fixtures);
                TestDefinition test = new TestDefinition { Id = c.TemplateId, Dimension = c.Dimension, SubDimension = c.SubDimension };
                // Through the answer and the request, as the dashboard sends it.
                TestCaseDefinition own = RequestReader.Read<TestCaseUpdateRequest>(Encoding.UTF8.GetBytes(ServerJson.Serialize(new { definition = TestCopier.Case(c, "pin", null) }))).Definition!;
                TestCheckResponse tried = new TestCheckResponse { Seed = 1 };
                await checker.RunCaseAsync(own, test, place, "definition", null, 0, tried, ct).ConfigureAwait(false);
                if (!tried.Valid) wrong.Add(c.CaseId + " " + String.Join("; ", tried.Problems.Take(2).Select(p => p.Field + " " + p.Message)));
                JsonObject template = new JsonObject { ["id"] = c.TemplateId, ["subDimension"] = c.SubDimension, ["casesOnly"] = true, ["cases"] = new JsonArray(TestText.Write(own, "pin")) };
                CaseInstance made = checker.Generate(template, c.Dimension, place, 7, 1).Single();
                CoreAssert.Equal(TestCopier.Content(c), TestCopier.Content(made), c.CaseId + " written out");
                CoreAssert.True(made.Kind == c.Kind && made.ToolIterations == c.ToolIterations && made.CurveParameter == c.CurveParameter && made.TestsAnswerLine == c.TestsAnswerLine && made.Parameters.OrderBy(p => p.Key).SequenceEqual(c.Parameters.OrderBy(p => p.Key)), c.CaseId + " counts the same");
            }
            CoreAssert.Equal("", String.Join("\n", wrong), "cases of " + cases.Count + " that cannot be stored");
        }

        private static async Task CopyBracesAsync(CancellationToken ct)
        {
            LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            TestCopier copier = new TestCopier(new TestChecker(_Evaluator));
            TestPlace place = new TestPlace("copy", "copy.json", loaded.Phrases, new Dictionary<string, string>());
            CaseInstance c = new CaseInstance { CaseId = "ambiguity.x/v0", TemplateId = "ambiguity.x", Dimension = "ambiguity", SubDimension = "ambiguity.clear" };
            SessionScript session = new SessionScript();
            session.Turns.Add(new TurnScript { User = "Write { { name } }.", Reference = new ReferenceResponse { Text = "a" } });
            c.Sessions.Add(session);
            c.Graders.Add(new GraderSpec { Type = "constraints", Checks = new List<CheckSpec> { new CheckSpec { Id = "a", Rule = "forbiddenPhrase", Values = new List<string> { "{{name}}", "{{{ other }}}" } } } });
            TestCopyResponse answer = new TestCopyResponse();
            await copier.CopyAsync(c, null, place, answer, ct).ConfigureAwait(false);
            CoreAssert.True(answer.Copyable && answer.Definition!.Parameters!["braces"].Pick!.Single() == "{{" && answer.Definition.Graders![0].Checks[0].Values![0] == "{{braces}}name}}", "braces stay text: " + ServerJson.Serialize(answer));
            // In a prompt the validation takes them for a forgotten value, so the copy is a written case, in which braces are text.
            session.Turns[0].User = "Write {{name}}.";
            await copier.CopyAsync(c, null, place, answer, ct).ConfigureAwait(false);
            CoreAssert.True(answer.Copyable && answer.Definition!.CasesOnly == true && answer.Definition.Cases!.Single().Prompt == "Write {{name}}.", "braces in a prompt");
            session.Turns[0].User = new string('x', TestLimits.MaxText + 1);
            await copier.CopyAsync(c, null, place, answer, ct).ConfigureAwait(false);
            CoreAssert.True(!answer.Copyable && answer.Definition == null && answer.CopyBlock == TestCopyBlocks.TooLarge, "a long prompt");
            session.Turns[0].User = "Read it.";
            session.Turns[0].Reference.ToolCalls.Add(new ToolCallPlan { Name = "read_file" });
            session.Turns.Add(new TurnScript { User = "Again" });
            await copier.CopyAsync(c, null, place, answer, ct).ConfigureAwait(false);
            CoreAssert.True(answer.Copyable, "calls in two turns");
        }

        private static void Checkers()
        {
            CoreAssert.Equal(String.Join("\n", _Evaluator.Checkers.Names.Order(StringComparer.Ordinal)), String.Join("\n", TestCheckers.All.Order(StringComparer.Ordinal)), "checkers");
        }

        private static void Patterns()
        {
            foreach (string[] row in new string[][]
            {
                Row(@"(?m)^1\. FALCON \(6\)\.?[ \t]*$", "0. X\n1. FALCON (6)\n2. Y", "1. FALCON (6)", "1. FALCON (6)"),
                Row(@"re:\bsingle[\s-]+sign[\s-]*on\b|\bsso\b", "It has SSO.", "SSO", "single sign on~sso"),
                Row(@"re:\balready\b.{0,40}\brefund", "", "", "already refund"),
                Row(@"re:^(?=.*\bred\b)(?=.*\bblue\b)", "", "", "red blue"),
                Row(@"re:```.{300,}```", "", "", "```\u2026```"),
                Row(@"0\W{0,3}1\W{0,3}2\W{0,3}3\W{0,3}4", "0-1-2-34", "0-1-2-34", "01234~0 1 2 3 4"),
                Row(@"^\d+$", "abc", "", "12"),
                Row(@"(a)\1", "aa", "aa", ""),
                Row(@"x*", "y", "", "x")
            })
            {
                TestPattern one = PatternExplainer.Explain(new List<string> { row[0], row[0] }, new List<string> { row[1] }).Single();
                CoreAssert.True(one.Valid && !one.Slow && one.Pattern == row[0], row[0] + " is read");
                CoreAssert.Equal(row[2], one.Match ?? "", row[0] + " match");
                CoreAssert.Equal(row[3], String.Join("~", one.Examples), row[0] + " examples");
            }
            CoreAssert.True(!PatternExplainer.Explain(new List<string> { "(" }, new List<string>()).Single().Valid, "a pattern that cannot be read");
            CoreAssert.True(PatternExplainer.Explain(new List<string> { "^(a+)+$" }, new List<string> { new string('a', 40) + "!" }).Single().Slow, "a pattern without end");
            CoreAssert.True(PatternExplainer.Explain(new List<string> { new string('(', 5000) + new string(')', 5000) }, new List<string>()).Single().Examples.Count == 0, "a deep pattern");
            CoreAssert.Equal(0, PatternExplainer.Explain(new List<string>(), new List<string>()).Count, "no pattern");
        }

        private static async Task PreviewsAsync(CancellationToken ct)
        {
            List<string> unexplained = new List<string>();
            LoadedSuites loaded = await _Evaluator.LoadSuitesAsync(new EvaluationRequest(), ct).ConfigureAwait(false);
            foreach (LoadedSuite suite in loaded.Suites)
            {
                foreach (CaseTemplate template in suite.Suite.Templates)
                {
                    foreach (CaseInstance c in _Evaluator.GenerateCases(loaded, Only(suite, template), 2, 1, Int32.MaxValue))
                    {
                        TemplatePreviewCase shown = TestText.Preview(c);
                        CoreAssert.True(shown.Sessions.Count == c.Sessions.Count && shown.Sessions.Sum(s => s.Turns.Count) == shown.Prompts.Count && shown.Graders.Sum(g => g.Checks.Count) == c.Graders.Sum(g => g.Checks.Count) && CodeLists.TestKinds.Contains(shown.Kind), c.CaseId + " is complete");
                        CoreAssert.True(shown.Graders.All(g => CodeLists.TestCheckTypes.Contains(g.Type)), c.CaseId + " types");
                        unexplained.AddRange(shown.Patterns.Where(x => !x.Valid || x.Slow || x.Match == null && x.Examples.Count < 1).Select(x => template.Id + " " + x.Pattern));
                        for (int i = 0; i < c.Sessions.Count; i++) CoreAssert.Equal((c.Sessions[i].Tools?.Actions.Count ?? 0) > 0, shown.Sessions[i].ActingTools.Count > 0, c.CaseId + " acting tools");
                    }
                }
            }
            CoreAssert.Equal("", String.Join("\n", unexplained.Distinct()), "patterns without an example");
        }
    }
}

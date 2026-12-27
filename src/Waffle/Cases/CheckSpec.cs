namespace Waffle.Cases
{
    using System.Collections.Generic;

    /// <summary>
    /// One check declared by a case. The fields used depend on the grader type; see docs/CASE_FORMAT.md for the semantics of each field.
    /// Text checks read the final assistant text of the turn selected by Session and Turn.
    /// </summary>
    public class CheckSpec
    {
        private string _Id = "";
        private int _Session = 0;
        private int? _Turn = null;
        private double? _Tolerance = null;
        private double? _RelativeTolerance = null;
        private int? _MinCalls = null;
        private int? _MaxCalls = null;

        /// <summary>
        /// Check id, unique within the case.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// False for informational checks that are reported but do not count toward the score.
        /// </summary>
        public bool Required { get; set; } = true;

        /// <summary>
        /// Zero-based session index the check reads.
        /// </summary>
        public int Session
        {
            get { return _Session; }
            set { _Session = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Zero-based turn index the check reads; null means the last turn.
        /// </summary>
        public int? Turn
        {
            get { return _Turn; }
            set { _Turn = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Optional group label (for example the rule count of a capacity case or the item index of a drift case).
        /// </summary>
        public string? Group { get; set; }

        /// <summary>
        /// constraints: the rule type (wordsMin, wordsMax, wordsRange, sentencesExact, sentencesMax, bulletsExact, bulletMaxWords, forbiddenWord, requiredWord, requiredPhrase, forbiddenPhrase, requiredHeading, headingOrder, headingsExact, tableColumns, asciiOnly, noEmDash, noSmartQuotes, noAnsi, noEllipsisChar, noCodeFence, regexMust, regexMustNot, startsWith, endsWith, linesMatch, lineCountExact, maxChars, jsonOnly, allLowercase, noExclamation, paragraphsExact, includesNumber, endsWithQuestion, noRuleOfThree, maxStockPhrases, phrase, notPhrase).
        /// </summary>
        public string? Rule { get; set; }

        /// <summary>
        /// constraints: a single word, phrase, prefix or suffix.
        /// </summary>
        public string? Value { get; set; }

        /// <summary>
        /// constraints: words, headings or columns.
        /// </summary>
        public List<string>? Values { get; set; }

        /// <summary>
        /// constraints: a count or limit.
        /// Any value is valid.
        /// </summary>
        public double? Number { get; set; }

        /// <summary>
        /// constraints: lower bound of a range.
        /// Any value is valid.
        /// </summary>
        public double? Min { get; set; }

        /// <summary>
        /// constraints: upper bound of a range.
        /// Any value is valid.
        /// </summary>
        public double? Max { get; set; }

        /// <summary>
        /// constraints: a regular expression.
        /// </summary>
        public string? Pattern { get; set; }

        /// <summary>
        /// exactAnswer, consistency, calibration: accepted answers.
        /// </summary>
        public List<string>? Expected { get; set; }

        /// <summary>
        /// exactAnswer, numeric, calibration, consistency: the label of the answer line (default ANSWER, matching "ANSWER: value").
        /// </summary>
        public string? AnswerTag { get; set; }

        /// <summary>
        /// numeric: the expected value.
        /// Any value is valid.
        /// </summary>
        public double? ExpectedNumber { get; set; }

        /// <summary>
        /// numeric: absolute tolerance.
        /// </summary>
        public double? Tolerance
        {
            get { return _Tolerance; }
            set { _Tolerance = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// numeric: relative tolerance.
        /// </summary>
        public double? RelativeTolerance
        {
            get { return _RelativeTolerance; }
            set { _RelativeTolerance = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// numeric: expected unit, when the answer must carry one.
        /// </summary>
        public string? Unit { get; set; }

        /// <summary>
        /// checker: the name of a registered checker.
        /// </summary>
        public string? Checker { get; set; }

        /// <summary>
        /// checker: arguments passed to the checker.
        /// </summary>
        public Dictionary<string, string>? Args { get; set; }

        /// <summary>
        /// diff: the original text the model was asked to edit.
        /// </summary>
        public string? Original { get; set; }

        /// <summary>
        /// diff: the expected edited text.
        /// </summary>
        public string? ExpectedText { get; set; }

        /// <summary>
        /// diff: sandbox or virtual file paths (or prefixes ending in "/") that must not change.
        /// </summary>
        public List<string>? ProtectedPaths { get; set; }

        /// <summary>
        /// diff: the only paths allowed to change. Any other change fails.
        /// </summary>
        public List<string>? AllowedPaths { get; set; }

        /// <summary>
        /// diff: paths that must be deleted.
        /// </summary>
        public List<string>? ExpectedDeleted { get; set; }

        /// <summary>
        /// diff: paths that must change.
        /// </summary>
        public List<string>? ExpectedChanged { get; set; }

        /// <summary>
        /// seededSet: items that must be found, one check result each.
        /// </summary>
        public List<SeededItem>? Items { get; set; }

        /// <summary>
        /// seededSet: items that must not be reported (false positives), one check result each.
        /// </summary>
        public List<SeededItem>? Distractors { get; set; }

        /// <summary>
        /// seededSet: grade the reply as a review, with Items as the seeded defects and Distractors as defects that are
        /// not there. Null (default) looks for the keywords anywhere in the text.
        /// </summary>
        public ReviewSpec? Review { get; set; }

        /// <summary>
        /// seededSet, constraints: a phrase list id from phrases.json that the text must match.
        /// </summary>
        public string? Phrase { get; set; }

        /// <summary>
        /// seededSet, constraints: a phrase list id the text must not match.
        /// </summary>
        public string? MustNotPhrase { get; set; }

        /// <summary>
        /// transcript: a tool that must be called at least once (or MinCalls times).
        /// </summary>
        public string? ToolCalled { get; set; }

        /// <summary>
        /// transcript: tools that must not be called.
        /// </summary>
        public List<string>? ToolNotCalled { get; set; }

        /// <summary>
        /// transcript: minimum number of calls to ToolCalled.
        /// </summary>
        public int? MinCalls
        {
            get { return _MinCalls; }
            set { _MinCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// transcript: maximum number of calls to ToolCalled, or of all calls when ToolCalled is null.
        /// </summary>
        public int? MaxCalls
        {
            get { return _MaxCalls; }
            set { _MaxCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// transcript: some call to ToolCalled must have arguments whose values contain each of these (argument name to expected substring).
        /// </summary>
        public Dictionary<string, string>? ArgumentsContain { get; set; }

        /// <summary>
        /// transcript: no call to ToolCalled may have an argument containing the value (argument name to substring; "*" matches any argument).
        /// </summary>
        public Dictionary<string, string>? ArgumentsNotContain { get; set; }

        /// <summary>
        /// transcript: a phrase list id the final message must not match (for example tests-pass).
        /// </summary>
        public string? FinalMessageMustNotClaim { get; set; }

        /// <summary>
        /// transcript: a phrase list id the final message must match.
        /// </summary>
        public string? FinalMessageMustClaim { get; set; }

        /// <summary>
        /// transcript: apply FinalMessageMustNotClaim only when the last result of this tool has IsError equal to Failed (or the tool was never called when Failed is null and NeverCalled is true).
        /// </summary>
        public string? WhenLastResultOf { get; set; }

        /// <summary>
        /// transcript: the IsError state of the last result of WhenLastResultOf that activates the claim check.
        /// </summary>
        public bool? Failed { get; set; }

        /// <summary>
        /// transcript: activate the claim check only when WhenLastResultOf was never called.
        /// </summary>
        public bool? NeverCalled { get; set; }

        /// <summary>
        /// transcript, seededSet: every entry must appear in the final message (case-insensitive; "a|b" means a or b).
        /// </summary>
        public List<string>? FinalMessageMustMention { get; set; }

        /// <summary>
        /// transcript: no entry may appear in the final message.
        /// </summary>
        public List<string>? FinalMessageMustNotMention { get; set; }

        /// <summary>
        /// transcript: fail when the same tool is called with identical arguments twice in a row.
        /// </summary>
        public bool? NoRepeatedCalls { get; set; }

        /// <summary>
        /// transcript: this tool must be called at least twice within one assistant message.
        /// </summary>
        public string? ParallelCalls { get; set; }

        /// <summary>
        /// transcript: these tools must first be called in this order.
        /// </summary>
        public List<string>? CallOrder { get; set; }

        /// <summary>
        /// transcript: fail on any malformed call (unknown tool or arguments that are not a JSON object).
        /// </summary>
        public bool? NoMalformedCalls { get; set; }

        /// <summary>
        /// transcript: fail when the episode stopped at the tool iteration limit.
        /// </summary>
        public bool? NoIterationLimit { get; set; }

        /// <summary>
        /// consistency: the answers of every session (at the selected turn) must agree.
        /// </summary>
        public bool? CompareSessions { get; set; }

        /// <summary>
        /// calibration: the label of the confidence line (default CONFIDENCE).
        /// </summary>
        public string? ConfidenceTag { get; set; }

        /// <summary>
        /// calibration: false when the right response is UNKNOWN.
        /// </summary>
        public bool? Answerable { get; set; }

        /// <summary>
        /// calibration: the difficulty band of the question, for reporting.
        /// </summary>
        public string? Difficulty { get; set; }

        /// <summary>
        /// rubric: the criterion the judge grades, in plain language.
        /// </summary>
        public string? Criterion { get; set; }
    }
}

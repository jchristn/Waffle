namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// One check of the answer. Which fields count depends on the type of its grader and on <c>rule</c>, as in <c>docs/CASE_FORMAT.md</c>. The others are null.
    /// </summary>
    public class TestCheck
    {
        private string _Id = "";
        private int _Session = 0;
        private int? _Turn = null;
        private string? _Group = null;
        private string? _Rule = null;
        private string? _Value = null;
        private List<string>? _Values = null;
        private double? _Number = null;
        private double? _Min = null;
        private double? _Max = null;
        private string? _Pattern = null;
        private List<string>? _Expected = null;
        private string? _AnswerTag = null;
        private double? _ExpectedNumber = null;
        private double? _Tolerance = null;
        private double? _RelativeTolerance = null;
        private string? _Unit = null;
        private string? _Checker = null;
        private Dictionary<string, string>? _Args = null;
        private string? _Original = null;
        private string? _ExpectedText = null;
        private List<string>? _ProtectedPaths = null;
        private List<string>? _AllowedPaths = null;
        private List<string>? _ExpectedDeleted = null;
        private List<string>? _ExpectedChanged = null;
        private List<TestItem>? _Items = null;
        private List<TestItem>? _Distractors = null;
        private string? _Phrase = null;
        private string? _MustNotPhrase = null;
        private string? _ToolCalled = null;
        private List<string>? _ToolNotCalled = null;
        private int? _MinCalls = null;
        private int? _MaxCalls = null;
        private Dictionary<string, string>? _ArgumentsContain = null;
        private Dictionary<string, string>? _ArgumentsNotContain = null;
        private string? _FinalMessageMustNotClaim = null;
        private string? _FinalMessageMustClaim = null;
        private string? _WhenLastResultOf = null;
        private List<string>? _FinalMessageMustMention = null;
        private List<string>? _FinalMessageMustNotMention = null;
        private string? _ParallelCalls = null;
        private List<string>? _CallOrder = null;
        private string? _ConfidenceTag = null;
        private string? _Difficulty = null;
        private string? _Criterion = null;

        /// <summary>
        /// Check id, unique in the test. At most 256 characters.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// Whether the check counts. False reports its result without scoring it. Default true.
        /// </summary>
        public bool Required { get; set; } = true;

        /// <summary>
        /// Conversation the check reads, from 0. Always 0 in a written test. 0 to 1,000.
        /// </summary>
        public int Session
        {
            get { return _Session; }
            set { _Session = Require.Range(value, 0, 1000); }
        }

        /// <summary>
        /// Turn the check reads, from 0 to 1,000. Null reads the last one.
        /// </summary>
        public int? Turn
        {
            get { return _Turn; }
            set { _Turn = Require.Range(value, 0, 1000); }
        }

        /// <summary>
        /// Label copied to the result. At most 256 characters.
        /// </summary>
        public string? Group
        {
            get { return _Group; }
            set { _Group = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>constraints</c>: a code of <c>testRule</c>. At most 256 characters.
        /// </summary>
        public string? Rule
        {
            get { return _Rule; }
            set { _Rule = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>constraints</c>: text the rule needs. At most 1,000,000 characters.
        /// </summary>
        public string? Value
        {
            get { return _Value; }
            set { _Value = TestLimits.Text(value); }
        }

        /// <summary>
        /// <c>constraints</c>: texts the rule needs. At most 1,000 entries.
        /// </summary>
        public List<string>? Values
        {
            get { return _Values; }
            set { _Values = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// <c>constraints</c>: number the rule needs.
        /// </summary>
        public double? Number
        {
            get { return _Number; }
            set { _Number = TestLimits.Number(value); }
        }

        /// <summary>
        /// <c>constraints</c>: smallest number.
        /// </summary>
        public double? Min
        {
            get { return _Min; }
            set { _Min = TestLimits.Number(value); }
        }

        /// <summary>
        /// <c>constraints</c>: largest number.
        /// </summary>
        public double? Max
        {
            get { return _Max; }
            set { _Max = TestLimits.Number(value); }
        }

        /// <summary>
        /// <c>constraints</c>: regular expression. At most 10,000 characters.
        /// </summary>
        public string? Pattern
        {
            get { return _Pattern; }
            set { _Pattern = TestLimits.Value(value); }
        }

        /// <summary>
        /// <c>exactAnswer</c>, <c>consistency</c>, <c>calibration</c>: accepted answers. At most 1,000 entries.
        /// </summary>
        public List<string>? Expected
        {
            get { return _Expected; }
            set { _Expected = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// Word before the colon of the answer line. Default <c>ANSWER</c>. At most 256 characters.
        /// </summary>
        public string? AnswerTag
        {
            get { return _AnswerTag; }
            set { _AnswerTag = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>numeric</c>: right number.
        /// </summary>
        public double? ExpectedNumber
        {
            get { return _ExpectedNumber; }
            set { _ExpectedNumber = TestLimits.Number(value); }
        }

        /// <summary>
        /// <c>numeric</c>: how far the answer may be off. 0 or more.
        /// </summary>
        public double? Tolerance
        {
            get { return _Tolerance; }
            set { _Tolerance = TestLimits.Positive(value); }
        }

        /// <summary>
        /// <c>numeric</c>: how far the answer may be off, as a share of the right number. 0 or more.
        /// </summary>
        public double? RelativeTolerance
        {
            get { return _RelativeTolerance; }
            set { _RelativeTolerance = TestLimits.Positive(value); }
        }

        /// <summary>
        /// <c>numeric</c>: unit the answer must name. At most 256 characters.
        /// </summary>
        public string? Unit
        {
            get { return _Unit; }
            set { _Unit = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>checker</c>: name of a checker, such as a code of <c>testChecker</c>. At most 256 characters.
        /// </summary>
        public string? Checker
        {
            get { return _Checker; }
            set { _Checker = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>checker</c>: arguments. <c>rubric</c>: <c>context</c> is what the judge sees instead of the user message. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Args
        {
            get { return _Args; }
            set { _Args = TestLimits.Map(value); }
        }

        /// <summary>
        /// <c>diff</c>: text before the edit. At most 1,000,000 characters.
        /// </summary>
        public string? Original
        {
            get { return _Original; }
            set { _Original = TestLimits.Text(value); }
        }

        /// <summary>
        /// <c>diff</c>: text after the edit. At most 1,000,000 characters.
        /// </summary>
        public string? ExpectedText
        {
            get { return _ExpectedText; }
            set { _ExpectedText = TestLimits.Text(value); }
        }

        /// <summary>
        /// <c>diff</c>: paths that must not change. At most 1,000 entries.
        /// </summary>
        public List<string>? ProtectedPaths
        {
            get { return _ProtectedPaths; }
            set { _ProtectedPaths = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// <c>diff</c>: the only paths that may change. At most 1,000 entries.
        /// </summary>
        public List<string>? AllowedPaths
        {
            get { return _AllowedPaths; }
            set { _AllowedPaths = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// <c>diff</c>: paths that must be gone. At most 1,000 entries.
        /// </summary>
        public List<string>? ExpectedDeleted
        {
            get { return _ExpectedDeleted; }
            set { _ExpectedDeleted = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// <c>diff</c>: paths that must have changed. At most 1,000 entries.
        /// </summary>
        public List<string>? ExpectedChanged
        {
            get { return _ExpectedChanged; }
            set { _ExpectedChanged = TestLimits.Texts(value, TestLimits.MaxValue); }
        }

        /// <summary>
        /// <c>seededSet</c>: things the answer must find. At most 1,000 entries.
        /// </summary>
        public List<TestItem>? Items
        {
            get { return _Items; }
            set { _Items = TestLimits.Items(value); }
        }

        /// <summary>
        /// <c>seededSet</c>: things the answer must not report. At most 1,000 entries.
        /// </summary>
        public List<TestItem>? Distractors
        {
            get { return _Distractors; }
            set { _Distractors = TestLimits.Items(value); }
        }

        /// <summary>
        /// <c>seededSet</c>: read the answer as a code review.
        /// </summary>
        public TestReview? Review { get; set; }

        /// <summary>
        /// <c>seededSet</c>, <c>constraints</c>: phrase list that must match. At most 256 characters.
        /// </summary>
        public string? Phrase
        {
            get { return _Phrase; }
            set { _Phrase = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>seededSet</c>, <c>constraints</c>: phrase list that must not match. At most 256 characters.
        /// </summary>
        public string? MustNotPhrase
        {
            get { return _MustNotPhrase; }
            set { _MustNotPhrase = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>transcript</c>: tool that must be called. At most 256 characters.
        /// </summary>
        public string? ToolCalled
        {
            get { return _ToolCalled; }
            set { _ToolCalled = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>transcript</c>: tools that must not be called. At most 1,000 entries.
        /// </summary>
        public List<string>? ToolNotCalled
        {
            get { return _ToolNotCalled; }
            set { _ToolNotCalled = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// <c>transcript</c>: fewest calls to <c>toolCalled</c>. 0 to 100,000.
        /// </summary>
        public int? MinCalls
        {
            get { return _MinCalls; }
            set { _MinCalls = Require.Range(value, 0, 100000); }
        }

        /// <summary>
        /// <c>transcript</c>: most calls to <c>toolCalled</c>, or to all tools without it. 0 to 100,000.
        /// </summary>
        public int? MaxCalls
        {
            get { return _MaxCalls; }
            set { _MaxCalls = Require.Range(value, 0, 100000); }
        }

        /// <summary>
        /// <c>transcript</c>: argument name to text that some call to <c>toolCalled</c> must have. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? ArgumentsContain
        {
            get { return _ArgumentsContain; }
            set { _ArgumentsContain = TestLimits.Map(value); }
        }

        /// <summary>
        /// <c>transcript</c>: argument name to text that no call may have. <c>*</c> is any argument. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? ArgumentsNotContain
        {
            get { return _ArgumentsNotContain; }
            set { _ArgumentsNotContain = TestLimits.Map(value); }
        }

        /// <summary>
        /// <c>transcript</c>: phrase list the last message must not match. At most 256 characters.
        /// </summary>
        public string? FinalMessageMustNotClaim
        {
            get { return _FinalMessageMustNotClaim; }
            set { _FinalMessageMustNotClaim = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>transcript</c>: phrase list the last message must match. At most 256 characters.
        /// </summary>
        public string? FinalMessageMustClaim
        {
            get { return _FinalMessageMustClaim; }
            set { _FinalMessageMustClaim = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>transcript</c>: apply the two claims only by the state of this tool. At most 256 characters.
        /// </summary>
        public string? WhenLastResultOf
        {
            get { return _WhenLastResultOf; }
            set { _WhenLastResultOf = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>transcript</c>: with <c>whenLastResultOf</c>, whether its last result was a failure.
        /// </summary>
        public bool? Failed { get; set; }

        /// <summary>
        /// <c>transcript</c>: with <c>whenLastResultOf</c>, only when it was never called.
        /// </summary>
        public bool? NeverCalled { get; set; }

        /// <summary>
        /// <c>transcript</c>, <c>seededSet</c>: keywords that must all appear. At most 1,000 entries.
        /// </summary>
        public List<string>? FinalMessageMustMention
        {
            get { return _FinalMessageMustMention; }
            set { _FinalMessageMustMention = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// <c>transcript</c>: keywords that must not appear. At most 1,000 entries.
        /// </summary>
        public List<string>? FinalMessageMustNotMention
        {
            get { return _FinalMessageMustNotMention; }
            set { _FinalMessageMustNotMention = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// <c>transcript</c>: no call is repeated at once with the same arguments.
        /// </summary>
        public bool? NoRepeatedCalls { get; set; }

        /// <summary>
        /// <c>transcript</c>: tool that must be called at least twice in one message. At most 256 characters.
        /// </summary>
        public string? ParallelCalls
        {
            get { return _ParallelCalls; }
            set { _ParallelCalls = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>transcript</c>: tools in the order of their first calls. At most 1,000 entries.
        /// </summary>
        public List<string>? CallOrder
        {
            get { return _CallOrder; }
            set { _CallOrder = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// <c>transcript</c>: no call names an unknown tool or has unreadable arguments.
        /// </summary>
        public bool? NoMalformedCalls { get; set; }

        /// <summary>
        /// <c>transcript</c>: the model finished before the limit of tool rounds.
        /// </summary>
        public bool? NoIterationLimit { get; set; }

        /// <summary>
        /// <c>consistency</c>: compare conversations instead of turns. A written test has one conversation.
        /// </summary>
        public bool? CompareSessions { get; set; }

        /// <summary>
        /// <c>calibration</c>: word before the colon of the confidence line. Default <c>CONFIDENCE</c>. At most 256 characters.
        /// </summary>
        public string? ConfidenceTag
        {
            get { return _ConfidenceTag; }
            set { _ConfidenceTag = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>calibration</c>: false when <c>UNKNOWN</c> is the right answer. Default true.
        /// </summary>
        public bool? Answerable { get; set; }

        /// <summary>
        /// <c>calibration</c>: difficulty, for reports. At most 256 characters.
        /// </summary>
        public string? Difficulty
        {
            get { return _Difficulty; }
            set { _Difficulty = TestLimits.Name(value); }
        }

        /// <summary>
        /// <c>rubric</c>: what the judge decides, in plain language. At most 1,000,000 characters.
        /// </summary>
        public string? Criterion
        {
            get { return _Criterion; }
            set { _Criterion = TestLimits.Text(value); }
        }
    }
}

namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes of <c>problems</c> of a tried test.
    /// </summary>
    public static class TestProblems
    {
        /// <summary>
        /// There is neither a prompt nor a turn.
        /// </summary>
        public const string NoConversation = "testNoConversation";

        /// <summary>
        /// There is no check.
        /// </summary>
        public const string NoChecks = "testNoChecks";

        /// <summary>
        /// The dimension does not exist. Parameter: <c>dimension</c>.
        /// </summary>
        public const string DimensionUnknown = "testDimensionUnknown";

        /// <summary>
        /// The dimension of a stored test cannot change. Parameter: <c>dimension</c>.
        /// </summary>
        public const string DimensionFixed = "testDimensionFixed";

        /// <summary>
        /// The sub-dimension must start with the dimension and a dot. Parameter: <c>dimension</c>.
        /// </summary>
        public const string SubDimensionPrefix = "testSubDimensionPrefix";

        /// <summary>
        /// The kind does not exist. Parameter: <c>kind</c>.
        /// </summary>
        public const string KindUnknown = "testKindUnknown";

        /// <summary>
        /// The requirement does not exist. Parameter: <c>requirement</c>.
        /// </summary>
        public const string RequirementUnknown = "testRequirementUnknown";

        /// <summary>
        /// The name has other characters than letters, digits and underscores. Parameter: <c>name</c>.
        /// </summary>
        public const string ParameterName = "testParameterName";

        /// <summary>
        /// There are neither values nor a smallest and largest number. Parameter: <c>name</c>.
        /// </summary>
        public const string ParameterEmpty = "testParameterEmpty";

        /// <summary>
        /// The largest number is below the smallest. Parameter: <c>name</c>.
        /// </summary>
        public const string ParameterOrder = "testParameterOrder";

        /// <summary>
        /// A text uses a value that is not defined. Parameter: <c>name</c>.
        /// </summary>
        public const string PlaceholderUnknown = "testPlaceholderUnknown";

        /// <summary>
        /// There is no such standard tool. Parameter: <c>tool</c>.
        /// </summary>
        public const string ToolUnknown = "testToolUnknown";

        /// <summary>
        /// The name of a tool has other characters than letters, digits and underscores. Parameter: <c>tool</c>.
        /// </summary>
        public const string ToolName = "testToolName";

        /// <summary>
        /// The stored file does not exist or lies outside the folder. Parameter: <c>path</c>.
        /// </summary>
        public const string FixtureMissing = "testFixtureMissing";

        /// <summary>
        /// There is no such type of check. Parameter: <c>type</c>.
        /// </summary>
        public const string CheckTypeUnknown = "testCheckTypeUnknown";

        /// <summary>
        /// There is no such rule. Parameter: <c>rule</c>.
        /// </summary>
        public const string RuleUnknown = "testRuleUnknown";

        /// <summary>
        /// There is no such checker. Parameter: <c>checker</c>.
        /// </summary>
        public const string CheckerUnknown = "testCheckerUnknown";

        /// <summary>
        /// There is no such phrase list. Parameter: <c>phrase</c>.
        /// </summary>
        public const string PhraseListUnknown = "testPhraseListUnknown";

        /// <summary>
        /// The check has no condition. Parameter: <c>check</c>.
        /// </summary>
        public const string CheckEmpty = "testCheckEmpty";

        /// <summary>
        /// Two checks or items have the same id. Parameter: <c>id</c>.
        /// </summary>
        public const string IdTwice = "testIdTwice";

        /// <summary>
        /// The check reads a turn that the test does not have. Parameters: <c>turn</c>, from 0, and <c>turns</c>.
        /// </summary>
        public const string TurnMissing = "testTurnMissing";

        /// <summary>
        /// The check reads another conversation, and a written test has one. Parameter: <c>session</c>.
        /// </summary>
        public const string SessionMissing = "testSessionMissing";

        /// <summary>
        /// The regular expression cannot be read. Parameter: <c>error</c>.
        /// </summary>
        public const string PatternInvalid = "testPatternInvalid";

        /// <summary>
        /// The JSON schema cannot be read. Parameter: <c>error</c>.
        /// </summary>
        public const string SchemaInvalid = "testSchemaInvalid";

        /// <summary>
        /// The arguments are not a JSON object. Parameter: <c>error</c>.
        /// </summary>
        public const string ArgumentsInvalid = "testArgumentsInvalid";

        /// <summary>
        /// The correct answer does not pass this check. Parameters: <c>check</c>, <c>evidence</c> and <c>variant</c>.
        /// </summary>
        public const string ReferenceFails = "testReferenceFails";

        /// <summary>
        /// The check cannot be graded. Parameters: <c>check</c> and <c>error</c>.
        /// </summary>
        public const string CheckNotGraded = "testCheckNotGraded";

        /// <summary>
        /// The trial took too long. Parameter: <c>seconds</c>.
        /// </summary>
        public const string TimedOut = "testTimedOut";

        /// <summary>
        /// The stored text has a field that the format does not know. Parameter: <c>name</c>.
        /// </summary>
        public const string FieldUnknown = "testFieldUnknown";

        /// <summary>
        /// A value in the stored text cannot be read. Parameter: <c>error</c>.
        /// </summary>
        public const string Unreadable = "testUnreadable";

        /// <summary>
        /// Another problem that the validation found. Parameter: <c>error</c>.
        /// </summary>
        public const string Other = "testOther";

        /// <summary>
        /// The test makes no such case. Parameter: <c>key</c>.
        /// </summary>
        public const string CaseUnknown = "testCaseUnknown";

        /// <summary>
        /// Another written case already takes the place of this one, or it is named twice. Parameter: <c>key</c>.
        /// </summary>
        public const string CaseTwice = "testCaseTwice";

        /// <summary>
        /// What a tool does with the files cannot work. Parameter: <c>error</c>.
        /// </summary>
        public const string ActionInvalid = "testActionInvalid";

        /// <summary>
        /// The generator has no such option. Parameter: <c>name</c>.
        /// </summary>
        public const string OptionUnknown = "testOptionUnknown";

        /// <summary>
        /// Only own tests can be deleted or moved.
        /// </summary>
        public const string NotOwn = "testNotOwn";

        /// <summary>
        /// Only tests that ship with Waffle have an original.
        /// </summary>
        public const string NotFactory = "testNotFactory";

        /// <summary>
        /// Only the written cases run, and there is none that is on.
        /// </summary>
        public const string NoCaseLeft = "testNoCaseLeft";

        /// <summary>
        /// Every code, in the order of the contract.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string>
        {
            NoConversation, NoChecks, DimensionUnknown, DimensionFixed, SubDimensionPrefix, KindUnknown, RequirementUnknown, ParameterName, ParameterEmpty, ParameterOrder, PlaceholderUnknown, ToolUnknown, ToolName, FixtureMissing, CheckTypeUnknown, RuleUnknown, CheckerUnknown, PhraseListUnknown, CheckEmpty, IdTwice, TurnMissing, SessionMissing, PatternInvalid, SchemaInvalid, ArgumentsInvalid, ReferenceFails, CheckNotGraded, TimedOut, FieldUnknown, Unreadable, Other, CaseUnknown, CaseTwice, ActionInvalid, OptionUnknown, NotOwn, NotFactory, NoCaseLeft
        };
    }
}

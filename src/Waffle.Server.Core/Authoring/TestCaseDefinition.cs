namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;
    using Waffle.Suites;

    /// <summary>
    /// A case that is written out. It is complete in itself: only the dimension, the sub-dimension and, when they are absent, <c>kind</c> and <c>requires</c> come from the test. Braces are plain text here.
    /// </summary>
    public class TestCaseDefinition
    {
        private string? _Id = null;
        private string? _Name = null;
        private string? _Replaces = null;
        private string? _Kind = null;
        private List<string>? _Requires = null;
        private string? _System = null;
        private string? _Prompt = null;
        private List<TestTurn>? _Turns = null;
        private List<TestSession>? _Sessions = null;
        private List<TestGrader>? _Graders = null;
        private string? _Reference = null;
        private List<TestToolCall>? _ReferenceToolCalls = null;
        private int? _ToolIterations = null;
        private Dictionary<string, string>? _Parameters = null;
        private string? _CurveParameter = null;
        private List<string>? _GridParameters = null;
        private Dictionary<string, string>? _Hints = null;

        /// <summary>
        /// Id of a case of your own: letters, digits, dashes and underscores, different from the others of the test. The server makes one when it is absent. At most 64 characters.
        /// </summary>
        public string? Id
        {
            get { return _Id; }
            set { _Id = Require.MaxLength(value, CaseKeys.MaxIdLength); }
        }

        /// <summary>
        /// Name for people. At most 200 characters.
        /// </summary>
        public string? Name
        {
            get { return _Name; }
            set { _Name = Require.MaxLength(value, TemplateCase.MaxNameLength); }
        }

        /// <summary>
        /// Whether runs use the case. Default true.
        /// </summary>
        public bool Enabled { get; set; } = true;

        /// <summary>
        /// Key of the generated case whose place it takes, or null. The server sets it when a generated case is changed. At most 256 characters.
        /// </summary>
        public string? Replaces
        {
            get { return _Replaces; }
            set { _Replaces = TestLimits.Name(value); }
        }

        /// <summary>
        /// A code of <c>testKind</c>. Null for the kind of the test. At most 256 characters.
        /// </summary>
        public string? Kind
        {
            get { return _Kind; }
            set { _Kind = TestLimits.Name(value); }
        }

        /// <summary>
        /// What the model needs, codes of <c>testRequirement</c>. Null for what the test needs. At most 1,000 entries.
        /// </summary>
        public List<string>? Requires
        {
            get { return _Requires; }
            set { _Requires = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// System prompt. Null for none. At most 1,000,000 characters.
        /// </summary>
        public string? System
        {
            get { return _System; }
            set { _System = TestLimits.Text(value); }
        }

        /// <summary>
        /// User message of a case with one turn. Not used when there are <c>turns</c>. At most 1,000,000 characters.
        /// </summary>
        public string? Prompt
        {
            get { return _Prompt; }
            set { _Prompt = TestLimits.Text(value); }
        }

        /// <summary>
        /// User messages of a case with several turns, in order. At most 1,000 entries.
        /// </summary>
        public List<TestTurn>? Turns
        {
            get { return _Turns; }
            set { _Turns = TestLimits.Items(value); }
        }

        /// <summary>
        /// Conversations of a case with several. <c>system</c>, <c>prompt</c>, <c>turns</c>, <c>tools</c>, <c>reference</c> and <c>referenceToolCalls</c> are not used beside them. At most 1,000 entries.
        /// </summary>
        public List<TestSession>? Sessions
        {
            get { return _Sessions; }
            set { _Sessions = TestLimits.Items(value); }
        }

        /// <summary>
        /// Tools, files and prepared results. Null for a case without tools.
        /// </summary>
        public TestTools? Tools { get; set; }

        /// <summary>
        /// How the answer is scored. At most 1,000 entries.
        /// </summary>
        public List<TestGrader>? Graders
        {
            get { return _Graders; }
            set { _Graders = TestLimits.Items(value); }
        }

        /// <summary>
        /// Correct answer of a case with one turn. At most 1,000,000 characters.
        /// </summary>
        public string? Reference
        {
            get { return _Reference; }
            set { _Reference = TestLimits.Text(value); }
        }

        /// <summary>
        /// Tool calls that a correct run of a case with one turn makes before its answer. At most 1,000 entries.
        /// </summary>
        public List<TestToolCall>? ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = TestLimits.Items(value); }
        }

        /// <summary>
        /// Most rounds of tool calls in a turn. 1 to 100. Null for the setting of the run.
        /// </summary>
        public int? ToolIterations
        {
            get { return _ToolIterations; }
            set { _ToolIterations = Require.Range(value, 1, 100); }
        }

        /// <summary>
        /// Whether the case tests that the model keeps to the form of the answer line. Default false.
        /// </summary>
        public bool TestsAnswerLine { get; set; } = false;

        /// <summary>
        /// Values recorded with the case, such as its size. They change nothing in the texts. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Parameters
        {
            get { return _Parameters; }
            set { _Parameters = TestLimits.Map(value); }
        }

        /// <summary>
        /// Name of the parameter by which reports draw a curve. At most 256 characters.
        /// </summary>
        public string? CurveParameter
        {
            get { return _CurveParameter; }
            set { _CurveParameter = TestLimits.Name(value); }
        }

        /// <summary>
        /// Names of the parameters by which reports draw a table. At most 1,000 entries.
        /// </summary>
        public List<string>? GridParameters
        {
            get { return _GridParameters; }
            set { _GridParameters = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Notes for the test models of Waffle. No model sees them. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Hints
        {
            get { return _Hints; }
            set { _Hints = TestLimits.Map(value); }
        }
    }
}

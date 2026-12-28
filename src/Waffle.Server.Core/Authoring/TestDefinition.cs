namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// A test that is written out: what the model is asked, the correct answer and how it is scored. The fields have the names and the meaning of a template in <c>docs/CASE_FORMAT.md</c>.
    /// </summary>
    public class TestDefinition
    {
        private string? _Id = null;
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _Kind = "standard";
        private List<string> _Requires = new List<string>();
        private string? _Description = null;
        private string? _System = null;
        private string? _Prompt = null;
        private List<string>? _Paraphrases = null;
        private List<TestTurn>? _Turns = null;
        private Dictionary<string, TestParameter>? _Parameters = null;
        private List<TestGrader>? _Graders = null;
        private string? _Reference = null;
        private List<TestToolCall>? _ReferenceToolCalls = null;
        private Dictionary<string, string>? _Hints = null;

        /// <summary>
        /// Test id, <c>&lt;dimension&gt;.&lt;name&gt;</c>. The server makes it when a test is created and never changes it. At most 256 characters.
        /// </summary>
        public string? Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Name(value); }
        }

        /// <summary>
        /// Dimension id. Cannot change after creation, because the id starts with it. At most 256 characters.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id, which starts with the dimension and a dot. At most 256 characters.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// A code of <c>testKind</c>. Default <c>standard</c>. At most 256 characters.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = TestLimits.Name(value) ?? "standard"; }
        }

        /// <summary>
        /// What the model needs, codes of <c>testRequirement</c>. Several turns and tools count without being named here. At most 1,000 entries.
        /// </summary>
        public List<string> Requires
        {
            get { return _Requires; }
            set { _Requires = TestLimits.Texts(value, TestLimits.MaxName) ?? new List<string>(); }
        }

        /// <summary>
        /// What the test finds out, in one sentence. At most 10,000 characters.
        /// </summary>
        public string? Description
        {
            get { return _Description; }
            set { _Description = TestLimits.Value(value); }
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
        /// User message of a test with one turn. Not used when there are <c>turns</c>. At most 1,000,000 characters.
        /// </summary>
        public string? Prompt
        {
            get { return _Prompt; }
            set { _Prompt = TestLimits.Text(value); }
        }

        /// <summary>
        /// Other wordings of <c>prompt</c>. Not used when there are <c>turns</c>. At most 1,000 entries.
        /// </summary>
        public List<string>? Paraphrases
        {
            get { return _Paraphrases; }
            set { _Paraphrases = TestLimits.Texts(value, TestLimits.MaxText); }
        }

        /// <summary>
        /// User messages of a test with several turns, in order. At most 1,000 entries.
        /// </summary>
        public List<TestTurn>? Turns
        {
            get { return _Turns; }
            set { _Turns = TestLimits.Items(value); }
        }

        /// <summary>
        /// Values that change from case to case, by name. A text uses one as <c>{{name}}</c>. Names have letters, digits and underscores. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, TestParameter>? Parameters
        {
            get { return _Parameters; }
            set { _Parameters = TestLimits.ItemMap(value); }
        }

        /// <summary>
        /// Tools, files and prepared results. Null for a test without tools.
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
        /// Correct answer of a test with one turn. At most 1,000,000 characters.
        /// </summary>
        public string? Reference
        {
            get { return _Reference; }
            set { _Reference = TestLimits.Text(value); }
        }

        /// <summary>
        /// Tool calls that a correct run of a test with one turn makes before its answer. At most 1,000 entries.
        /// </summary>
        public List<TestToolCall>? ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = TestLimits.Items(value); }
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

namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// Another form of a user message. It is used when every condition that it sets holds after the turn before.
    /// </summary>
    public class TestBranch
    {
        private string _Id = "";
        private List<string>? _Called = null;
        private List<TestToolRule>? _Rules = null;
        private List<string>? _Said = null;
        private string _User = "";
        private string? _Tag = null;
        private string? _Reference = null;
        private Dictionary<string, string>? _Hints = null;
        private List<TestToolCall>? _ReferenceToolCalls = null;

        /// <summary>
        /// Name, unique in its turn. At most 256 characters.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = TestLimits.Name(value) ?? ""; }
        }

        /// <summary>
        /// One of these tools worked since the last user message. Null for no condition. At most 1,000 entries.
        /// </summary>
        public List<string>? Called
        {
            get { return _Called; }
            set { _Called = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// The simulated files meet all of these rules. Null for no condition. At most 1,000 entries.
        /// </summary>
        public List<TestToolRule>? Rules
        {
            get { return _Rules; }
            set { _Rules = TestLimits.Items(value); }
        }

        /// <summary>
        /// The last reply contains one of these keywords. Null for no condition. At most 1,000 entries of 256 characters.
        /// </summary>
        public List<string>? Said
        {
            get { return _Said; }
            set { _Said = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// User message. At most 1,000,000 characters.
        /// </summary>
        public string User
        {
            get { return _User; }
            set { _User = TestLimits.Text(value) ?? ""; }
        }

        /// <summary>
        /// Label of the turn, recorded with its cases. At most 256 characters.
        /// </summary>
        public string? Tag
        {
            get { return _Tag; }
            set { _Tag = TestLimits.Name(value); }
        }

        /// <summary>
        /// Correct answer in this branch. At most 1,000,000 characters.
        /// </summary>
        public string? Reference
        {
            get { return _Reference; }
            set { _Reference = TestLimits.Text(value); }
        }

        /// <summary>
        /// Notes for the test models of Waffle. No model sees them. At most 1,000 entries.
        /// </summary>
        public Dictionary<string, string>? Hints
        {
            get { return _Hints; }
            set { _Hints = TestLimits.Map(value); }
        }

        /// <summary>
        /// Tool calls that a correct run makes in this branch before its answer. At most 1,000 entries.
        /// </summary>
        public List<TestToolCall>? ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = TestLimits.Items(value); }
        }
    }
}

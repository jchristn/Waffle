namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// One user message of a test, with the correct answer to it.
    /// </summary>
    public class TestTurn
    {
        private string _User = "";
        private string? _Tag = null;
        private string? _Given = null;
        private string? _Reference = null;
        private Dictionary<string, string>? _Hints = null;
        private List<TestToolCall>? _ReferenceToolCalls = null;
        private List<TestBranch>? _Branches = null;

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
        /// Fixed reply of the assistant: the model is not asked in this turn and finds the text in the conversation as its own reply. Null asks the model. Not in the last turn, and not beside <c>reference</c>. At most 1,000,000 characters.
        /// </summary>
        public string? Given
        {
            get { return _Given; }
            set { _Given = TestLimits.Text(value); }
        }

        /// <summary>
        /// Correct answer to this turn. At most 1,000,000 characters.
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
        /// Tool calls that a correct run makes in this turn before its answer. At most 1,000 entries.
        /// </summary>
        public List<TestToolCall>? ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = TestLimits.Items(value); }
        }

        /// <summary>
        /// What the user says instead, depending on what the model did in the turn before. The first one that fits is used. Null for a fixed
        /// message. At most 100 entries.
        /// </summary>
        public List<TestBranch>? Branches
        {
            get { return _Branches; }
            set { _Branches = TestLimits.Items(value, TurnBranch.MaxBranches); }
        }
    }
}

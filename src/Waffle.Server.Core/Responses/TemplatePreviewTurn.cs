namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// One turn of a generated case.
    /// </summary>
    public class TemplatePreviewTurn
    {
        private string _User = "";
        private string _Reference = "";
        private List<TestToolCall> _ReferenceToolCalls = new List<TestToolCall>();
        private List<TestBranch>? _Branches = null;

        /// <summary>
        /// User message.
        /// </summary>
        public string User
        {
            get { return _User; }
            set { _User = value ?? ""; }
        }

        /// <summary>
        /// Label of the turn.
        /// </summary>
        public string? Tag { get; set; }

        /// <summary>
        /// Fixed reply of the assistant, which the model finds in the conversation as its own. Null when the model is asked.
        /// </summary>
        public string? Given { get; set; }

        /// <summary>
        /// Correct answer. Empty in a turn with a fixed reply.
        /// </summary>
        public string Reference
        {
            get { return _Reference; }
            set { _Reference = value ?? ""; }
        }

        /// <summary>
        /// Tool calls a correct run makes before its answer.
        /// </summary>
        public List<TestToolCall> ReferenceToolCalls
        {
            get { return _ReferenceToolCalls; }
            set { _ReferenceToolCalls = Require.NoNulls(value); }
        }

        /// <summary>
        /// What the user says instead, depending on what the model did in the turn before. Null for a fixed message.
        /// </summary>
        public List<TestBranch>? Branches
        {
            get { return _Branches; }
            set { _Branches = value == null ? null : Require.NoNulls(value); }
        }
    }
}

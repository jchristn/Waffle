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
        /// Correct answer.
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
    }
}

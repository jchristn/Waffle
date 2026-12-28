namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// One generated case.
    /// </summary>
    public class TemplatePreviewCase
    {
        private string _CaseId = "";
        private int _Variant = 0;
        private List<string> _Prompts = new List<string>();
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();
        private string _Kind = "";
        private List<TemplatePreviewSession> _Sessions = new List<TemplatePreviewSession>();
        private List<TestGrader> _Graders = new List<TestGrader>();
        private List<TestPattern> _Patterns = new List<TestPattern>();

        /// <summary>
        /// Case id.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Variant.
        /// </summary>
        public int Variant
        {
            get { return _Variant; }
            set { _Variant = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// System prompt.
        /// </summary>
        public string? System { get; set; }

        /// <summary>
        /// User messages in order.
        /// </summary>
        public List<string> Prompts
        {
            get { return _Prompts; }
            set { _Prompts = Require.NoNulls(value); }
        }

        /// <summary>
        /// Generated parameters.
        /// </summary>
        public Dictionary<string, string> Parameters
        {
            get { return _Parameters; }
            set { _Parameters = Require.NoNulls(value); }
        }

        /// <summary>
        /// Reference reply.
        /// </summary>
        public string? Reference { get; set; }

        /// <summary>
        /// A code of <c>testKind</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }

        /// <summary>
        /// Every conversation, complete.
        /// </summary>
        public List<TemplatePreviewSession> Sessions
        {
            get { return _Sessions; }
            set { _Sessions = Require.NoNulls(value); }
        }

        /// <summary>
        /// How the case is scored, with its values filled in.
        /// </summary>
        public List<TestGrader> Graders
        {
            get { return _Graders; }
            set { _Graders = Require.NoNulls(value); }
        }

        /// <summary>
        /// The regular expressions of the case, explained by examples.
        /// </summary>
        public List<TestPattern> Patterns
        {
            get { return _Patterns; }
            set { _Patterns = Require.NoNulls(value); }
        }
    }
}

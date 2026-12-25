namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// One generated case.
    /// </summary>
    public class TemplatePreviewCase
    {
        private string _CaseId = "";
        private int _Variant = 0;
        private List<string> _Prompts = new List<string>();
        private Dictionary<string, string> _Parameters = new Dictionary<string, string>();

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
    }
}

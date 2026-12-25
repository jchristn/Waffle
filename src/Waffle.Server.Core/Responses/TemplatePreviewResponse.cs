namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// Generated cases of a template.
    /// </summary>
    public class TemplatePreviewResponse
    {
        private string _TemplateId = "";
        private List<TemplatePreviewCase> _Cases = new List<TemplatePreviewCase>();

        /// <summary>
        /// Template id.
        /// </summary>
        public string TemplateId
        {
            get { return _TemplateId; }
            set { _TemplateId = value ?? ""; }
        }

        /// <summary>
        /// Seed used. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Cases, at most 20.
        /// </summary>
        public List<TemplatePreviewCase> Cases
        {
            get { return _Cases; }
            set { _Cases = Require.NoNulls(value); }
        }
    }
}

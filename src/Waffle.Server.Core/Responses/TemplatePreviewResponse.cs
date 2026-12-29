namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Generated cases of a template.
    /// </summary>
    public class TemplatePreviewResponse
    {
        private string _TemplateId = "";
        private FactoryTestsEnum _FactoryTests = FactoryTestsEnum.Original;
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

        /// <summary>
        /// Version of the tests that ship with Waffle that the cases come from.
        /// </summary>
        public FactoryTestsEnum FactoryTests
        {
            get { return _FactoryTests; }
            set { _FactoryTests = Require.Defined(value); }
        }

        /// <summary>
        /// Whether the test differs from its original in this version.
        /// </summary>
        public bool Changed { get; set; }

        /// <summary>
        /// Whether runs use the test. The cases of a test that is off are shown all the same.
        /// </summary>
        public bool Enabled { get; set; }
    }
}

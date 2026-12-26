namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;

    /// <summary>
    /// Cases to preview.
    /// </summary>
    public class TemplatePreviewRequest
    {
        private int? _Variants = null;
        private List<string>? _SuiteIds = null;

        /// <summary>
        /// Seed. Default 1. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Variants to generate. Default 1. Minimum 1, maximum 20.
        /// </summary>
        public int? Variants
        {
            get { return _Variants; }
            set { _Variants = Require.Range(value, 1, 20); }
        }

        /// <summary>
        /// Stored suites to load beside the built-in ones, at most 32.
        /// </summary>
        public List<string>? SuiteIds
        {
            get { return _SuiteIds; }
            set { _SuiteIds = Require.NoNullsIfGiven(value); }
        }
    }
}

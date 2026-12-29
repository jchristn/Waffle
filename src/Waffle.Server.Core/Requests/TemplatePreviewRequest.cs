namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Cases to preview.
    /// </summary>
    public class TemplatePreviewRequest
    {
        private int? _Variants = null;
        private List<string>? _SuiteIds = null;
        private FactoryTestsEnum? _FactoryTests = null;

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

        /// <summary>
        /// Version of a test that ships with Waffle. Default <c>changed</c> when the tenant has changes, otherwise <c>original</c>.
        /// </summary>
        public FactoryTestsEnum? FactoryTests
        {
            get { return _FactoryTests; }
            set { _FactoryTests = Require.Defined(value); }
        }
    }
}

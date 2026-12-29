namespace Waffle.Server.Core.Requests
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// Case to copy into a test of its own.
    /// </summary>
    public class TestCopyRequest
    {
        private int? _Variant = null;
        private string? _CaseId = null;
        private List<string>? _SuiteIds = null;
        private TestCopyCasesEnum? _Cases = null;
        private int? _Count = null;
        private FactoryTestsEnum? _FactoryTests = null;

        /// <summary>
        /// Seed of the case, as in the preview. Default 1. Any value is valid.
        /// </summary>
        public int? Seed { get; set; }

        /// <summary>
        /// Variant of the case, 0 to 19. Default 0.
        /// </summary>
        public int? Variant
        {
            get { return _Variant; }
            set { _Variant = Require.Range(value, 0, 19); }
        }

        /// <summary>
        /// Case id from the preview, for a template that makes several cases of a variant. Default: the first. At most 512 characters.
        /// </summary>
        public string? CaseId
        {
            get { return _CaseId; }
            set { _CaseId = Require.MaxLength(value, 512); }
        }

        /// <summary>
        /// Stored suites to load beside the built-in ones, at most 32.
        /// </summary>
        public List<string>? SuiteIds
        {
            get { return _SuiteIds; }
            set { _SuiteIds = TestLimits.Texts(value, 512, 32); }
        }

        /// <summary>
        /// How many cases to take over. Default <c>one</c>, the case of <c>variant</c> or <c>caseId</c>. The others give a test with that many written cases.
        /// </summary>
        public TestCopyCasesEnum? Cases
        {
            get { return _Cases; }
            set { _Cases = Require.Defined(value); }
        }

        /// <summary>
        /// Number of cases for <c>count</c>. 1 to 500.
        /// </summary>
        public int? Count
        {
            get { return _Count; }
            set { _Count = Require.Range(value, 1, 500); }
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

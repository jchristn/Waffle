namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;
    using Waffle.Server.Core.Enums;

    /// <summary>
    /// A case of a test as a definition that can be changed.
    /// </summary>
    public class TestCaseDetail
    {
        private string _TestId = "";
        private string _SuiteId = "";
        private string _TestHash = "";
        private string _Key = "";
        private string _CaseId = "";
        private TestCaseOriginEnum _Origin = TestCaseOriginEnum.Generated;
        private string _Dimension = "";
        private string _SubDimension = "";
        private TestCaseDefinition _Definition = new TestCaseDefinition();
        private List<TestPattern> _Patterns = new List<TestPattern>();

        /// <summary>
        /// Test id.
        /// </summary>
        public string TestId
        {
            get { return _TestId; }
            set { _TestId = value ?? ""; }
        }

        /// <summary>
        /// Record id of the stored suite.
        /// </summary>
        public string SuiteId
        {
            get { return _SuiteId; }
            set { _SuiteId = value ?? ""; }
        }

        /// <summary>
        /// Hash of the test now. Send it back with a change.
        /// </summary>
        public string TestHash
        {
            get { return _TestHash; }
            set { _TestHash = value ?? ""; }
        }

        /// <summary>
        /// Key in its test.
        /// </summary>
        public string Key
        {
            get { return _Key; }
            set { _Key = value ?? ""; }
        }

        /// <summary>
        /// Case id, as in results.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Seed of the generated case. A case of your own does not depend on it. Any value is valid.
        /// </summary>
        public int Seed { get; set; }

        /// <summary>
        /// Where it comes from.
        /// </summary>
        public TestCaseOriginEnum Origin
        {
            get { return _Origin; }
            set { _Origin = Require.Defined(value); }
        }

        /// <summary>
        /// Whether runs use it.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Dimension of the test.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension of the test.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// The case, ready to change, whatever its origin.
        /// </summary>
        public TestCaseDefinition Definition
        {
            get { return _Definition; }
            set { _Definition = value ?? new TestCaseDefinition(); }
        }

        /// <summary>
        /// The generated case that a changed one takes the place of, with the seed of the request. Null for others, or when the test does not make it any more.
        /// </summary>
        public TestCaseDefinition? Original { get; set; }

        /// <summary>
        /// Whether the case can be changed by a role that may.
        /// </summary>
        public bool Editable { get; set; }

        /// <summary>
        /// A code of <c>testCopyBlock</c> that says why a generated case cannot be written out. Null when it can be changed.
        /// </summary>
        public string? EditBlock { get; set; }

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

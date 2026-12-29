namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;
    using Waffle.Server.Core.Authoring;

    /// <summary>
    /// A test with its place and what can be done with it.
    /// </summary>
    public class TestDetail
    {
        private string _Id = "";
        private string _SuiteId = "";
        private string _SuiteName = "";
        private string _SuiteHash = "";
        private string _Suite = "";
        private int _SuiteVersion = 0;
        private string _Path = "";
        private string _TestHash = "";
        private int _CaseCount = 0;
        private int _OwnCases = 0;
        private List<TestOption> _Options = new List<TestOption>();
        private TestDefinition _Definition = new TestDefinition();
        private List<FieldError> _Problems = new List<FieldError>();

        /// <summary>
        /// Test id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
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
        /// Name of the stored suite.
        /// </summary>
        public string SuiteName
        {
            get { return _SuiteName; }
            set { _SuiteName = value ?? ""; }
        }

        /// <summary>
        /// Hash of the suite now. Send it back with a change.
        /// </summary>
        public string SuiteHash
        {
            get { return _SuiteHash; }
            set { _SuiteHash = value ?? ""; }
        }

        /// <summary>
        /// Whether the whole suite passed validation. A run cannot use it otherwise.
        /// </summary>
        public bool SuiteValid { get; set; } = false;

        /// <summary>
        /// Suite id in the document, as reports show it.
        /// </summary>
        public string Suite
        {
            get { return _Suite; }
            set { _Suite = value ?? ""; }
        }

        /// <summary>
        /// Version of the document. Each change to one of its tests raises it by 1.
        /// </summary>
        public int SuiteVersion
        {
            get { return _SuiteVersion; }
            set { _SuiteVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Path of the document in the suite.
        /// </summary>
        public string Path
        {
            get { return _Path; }
            set { _Path = value ?? ""; }
        }

        /// <summary>
        /// Whether it ships with Waffle.
        /// </summary>
        public bool BuiltIn { get; set; } = false;

        /// <summary>
        /// The test. With <c>generator</c> or <c>editBlock</c> <c>unreadable</c> it has only what the document says plainly, so show the cases of the preview instead.
        /// </summary>
        public TestDefinition Definition
        {
            get { return _Definition; }
            set { _Definition = value ?? new TestDefinition(); }
        }

        /// <summary>
        /// Generator that makes its cases, or null for a written test.
        /// </summary>
        public string? Generator { get; set; }

        /// <summary>
        /// Whether the test can be changed by a role that may.
        /// </summary>
        public bool Editable { get; set; } = false;

        /// <summary>
        /// A code of <c>testEditBlock</c>. Null when it can be changed.
        /// </summary>
        public string? EditBlock { get; set; }

        /// <summary>
        /// Whether the example that a copy takes without other wishes can be copied.
        /// </summary>
        public bool Copyable { get; set; } = false;

        /// <summary>
        /// A code of <c>testCopyBlock</c>. Null when it can be copied.
        /// </summary>
        public string? CopyBlock { get; set; }

        /// <summary>
        /// Whether the stored text of this test has comments. A change drops them. Comments elsewhere in the file stay.
        /// </summary>
        public bool HasComments { get; set; } = false;

        /// <summary>
        /// What is wrong with the stored test, at most 100, as in <c>TestCheckResponse</c>. Empty for built-in tests.
        /// </summary>
        public List<FieldError> Problems
        {
            get { return _Problems; }
            set { _Problems = Require.NoNulls(value); }
        }

        /// <summary>
        /// Hash of the test now. Send it back with a change of its cases or settings.
        /// </summary>
        public string TestHash
        {
            get { return _TestHash; }
            set { _TestHash = value ?? ""; }
        }

        /// <summary>
        /// Whether runs use the test.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Whether only the written cases run.
        /// </summary>
        public bool CasesOnly { get; set; }

        /// <summary>
        /// Whether the cases and settings can be changed by a role that may, also when <c>editable</c> is false. False only for a test that cannot be read.
        /// </summary>
        public bool CasesEditable { get; set; }

        /// <summary>
        /// Cases that a run with default settings uses.
        /// </summary>
        public int CaseCount
        {
            get { return _CaseCount; }
            set { _CaseCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Written cases, those that are off included.
        /// </summary>
        public int OwnCases
        {
            get { return _OwnCases; }
            set { _OwnCases = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Numbers that the generator uses and that can be changed. Empty for a written test.
        /// </summary>
        public List<TestOption> Options
        {
            get { return _Options; }
            set { _Options = Require.NoNulls(value); }
        }

        /// <summary>
        /// What the tenant changed in a test that ships with Waffle. Null for the original and for own tests.
        /// </summary>
        public TestChange? Change { get; set; }
    }
}

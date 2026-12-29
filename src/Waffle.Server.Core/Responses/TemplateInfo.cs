namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// A case template.
    /// </summary>
    public class TemplateInfo
    {
        private string _Id = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private string _Kind = "";
        private string _Suite = "";
        private int _SuiteVersion = 0;
        private string _Source = "";
        private List<string> _Requires = new List<string>();
        private List<string> _Graders = new List<string>();
        private string _SuiteId = "";
        private string _SuiteName = "";
        private string _TestHash = "";
        private int _CaseCount = 0;

        /// <summary>
        /// Template id.
        /// </summary>
        public string Id
        {
            get { return _Id; }
            set { _Id = value ?? ""; }
        }

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// <c>trap</c>, <c>control</c> or <c>standard</c>.
        /// </summary>
        public string Kind
        {
            get { return _Kind; }
            set { _Kind = value ?? ""; }
        }

        /// <summary>
        /// Suite id.
        /// </summary>
        public string Suite
        {
            get { return _Suite; }
            set { _Suite = value ?? ""; }
        }

        /// <summary>
        /// Suite version.
        /// </summary>
        public int SuiteVersion
        {
            get { return _SuiteVersion; }
            set { _SuiteVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Where it was loaded from.
        /// </summary>
        public string Source
        {
            get { return _Source; }
            set { _Source = value ?? ""; }
        }

        /// <summary>
        /// Description.
        /// </summary>
        public string? Description { get; set; }

        /// <summary>
        /// Capabilities the subject needs.
        /// </summary>
        public List<string> Requires
        {
            get { return _Requires; }
            set { _Requires = Require.NoNulls(value); }
        }

        /// <summary>
        /// Generator, for generated cases.
        /// </summary>
        public string? Generator { get; set; }

        /// <summary>
        /// Graders.
        /// </summary>
        public List<string> Graders
        {
            get { return _Graders; }
            set { _Graders = Require.NoNulls(value); }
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
        /// Whether it ships with Waffle.
        /// </summary>
        public bool BuiltIn { get; set; } = false;

        /// <summary>
        /// Whether a role that may can change it. False for built-in and generated templates and for one that cannot be read.
        /// </summary>
        public bool Editable { get; set; } = false;

        /// <summary>
        /// Hash of the test now. Send it back with a change.
        /// </summary>
        public string TestHash
        {
            get { return _TestHash; }
            set { _TestHash = value ?? ""; }
        }

        /// <summary>
        /// Whether runs use it.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// Whether the tenant changed it. Always false for own tests.
        /// </summary>
        public bool Changed { get; set; }

        /// <summary>
        /// Cases that a run with default settings uses. 0 for a test that is off.
        /// </summary>
        public int CaseCount
        {
            get { return _CaseCount; }
            set { _CaseCount = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether its cases and settings can be changed by a role that may.
        /// </summary>
        public bool CasesEditable { get; set; }
    }
}

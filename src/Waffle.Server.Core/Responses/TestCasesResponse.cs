namespace Waffle.Server.Core.Responses
{
    using System.Collections.Generic;

    /// <summary>
    /// What a change of the cases of a test did.
    /// </summary>
    public class TestCasesResponse
    {
        private string _TestHash = "";
        private string _SuiteHash = "";
        private List<TestCaseInfo> _Cases = new List<TestCaseInfo>();
        private List<TestCasePlacement> _Removed = new List<TestCasePlacement>();

        /// <summary>
        /// Hash of the test after the change. Send it back with the next one.
        /// </summary>
        public string TestHash
        {
            get { return _TestHash; }
            set { _TestHash = value ?? ""; }
        }

        /// <summary>
        /// Hash of the suite after the change.
        /// </summary>
        public string SuiteHash
        {
            get { return _SuiteHash; }
            set { _SuiteHash = value ?? ""; }
        }

        /// <summary>
        /// The cases that are new or different now.
        /// </summary>
        public List<TestCaseInfo> Cases
        {
            get { return _Cases; }
            set { _Cases = Require.NoNulls(value); }
        }

        /// <summary>
        /// Written cases that are gone. Send them as <c>cases</c> of a <c>TestCaseRequest</c> to undo it.
        /// </summary>
        public List<TestCasePlacement> Removed
        {
            get { return _Removed; }
            set { _Removed = Require.NoNulls(value); }
        }
    }
}

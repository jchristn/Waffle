namespace Waffle.Server.Core.Responses
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// A change of a test that ships with Waffle. It belongs to one tenant.
    /// </summary>
    public class TestChange
    {
        private string _TestId = "";
        private string _SuiteId = "";
        private string _Suite = "";
        private string _TestHash = "";
        private int _BaseVersion = 0;
        private int _SuiteVersion = 0;
        private List<string> _Differences = new List<string>();
        private int _CasesAdded = 0;
        private int _CasesChanged = 0;
        private int _CasesRemoved = 0;
        private DateTime _CreatedUtc = Require.Now();
        private DateTime _UpdatedUtc = Require.Now();
        private List<FieldError> _Problems = new List<FieldError>();

        /// <summary>
        /// Test id.
        /// </summary>
        public string TestId
        {
            get { return _TestId; }
            set { _TestId = value ?? ""; }
        }

        /// <summary>
        /// Record id of the suite that ships with Waffle.
        /// </summary>
        public string SuiteId
        {
            get { return _SuiteId; }
            set { _SuiteId = value ?? ""; }
        }

        /// <summary>
        /// Suite id, as reports show it.
        /// </summary>
        public string Suite
        {
            get { return _Suite; }
            set { _Suite = value ?? ""; }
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
        /// Version of the suite that the change was made from.
        /// </summary>
        public int BaseVersion
        {
            get { return _BaseVersion; }
            set { _BaseVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Version of the suite now. When it differs, Waffle was updated since, so have a look at the change.
        /// </summary>
        public int SuiteVersion
        {
            get { return _SuiteVersion; }
            set { _SuiteVersion = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether runs use the test.
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// What differs from the original, codes of <c>testDifference</c>.
        /// </summary>
        public List<string> Differences
        {
            get { return _Differences; }
            set { _Differences = Require.NoNulls(value); }
        }

        /// <summary>
        /// Cases that were added.
        /// </summary>
        public int CasesAdded
        {
            get { return _CasesAdded; }
            set { _CasesAdded = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Generated cases that were changed.
        /// </summary>
        public int CasesChanged
        {
            get { return _CasesChanged; }
            set { _CasesChanged = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Generated cases that are left out.
        /// </summary>
        public int CasesRemoved
        {
            get { return _CasesRemoved; }
            set { _CasesRemoved = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// User that changed it last.
        /// </summary>
        public string? ChangedByUserId { get; set; }

        /// <summary>
        /// Name of that user at the time.
        /// </summary>
        public string? ChangedByName { get; set; }

        /// <summary>
        /// When it was changed first.
        /// </summary>
        public DateTime CreatedUtc
        {
            get { return _CreatedUtc; }
            set { _CreatedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// When it was changed last.
        /// </summary>
        public DateTime UpdatedUtc
        {
            get { return _UpdatedUtc; }
            set { _UpdatedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Why no run can use the change any more, for example because an update of Waffle removed the test. Usually empty.
        /// </summary>
        public List<FieldError> Problems
        {
            get { return _Problems; }
            set { _Problems = Require.NoNulls(value); }
        }
    }
}

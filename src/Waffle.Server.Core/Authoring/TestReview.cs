namespace Waffle.Server.Core.Authoring
{
    using System.Collections.Generic;

    /// <summary>
    /// How an answer is read as a code review. A null field has the default of <c>docs/CASE_FORMAT.md</c>.
    /// </summary>
    public class TestReview
    {
        private string? _Format = null;
        private List<string>? _Scores = null;
        private List<string>? _ApproveWords = null;
        private List<string>? _RejectWords = null;
        private List<string>? _NonBlockingWords = null;
        private string? _VerdictTag = null;
        private int? _LineTolerance = null;
        private int? _MaxLineSpan = null;
        private int? _MaxFalsePositives = null;
        private int? _MaxUnrelated = null;

        /// <summary>
        /// A code of <c>testReviewFormat</c>. Default <c>auto</c>. At most 256 characters.
        /// </summary>
        public string? Format
        {
            get { return _Format; }
            set { _Format = TestLimits.Name(value); }
        }

        /// <summary>
        /// Measures that count, codes of <c>testReviewMeasure</c>. Default all. At most 1,000 entries.
        /// </summary>
        public List<string>? Scores
        {
            get { return _Scores; }
            set { _Scores = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Words that approve the change. At most 1,000 entries.
        /// </summary>
        public List<string>? ApproveWords
        {
            get { return _ApproveWords; }
            set { _ApproveWords = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Words that reject it. At most 1,000 entries.
        /// </summary>
        public List<string>? RejectWords
        {
            get { return _RejectWords; }
            set { _RejectWords = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Words that mark a finding as optional. At most 1,000 entries.
        /// </summary>
        public List<string>? NonBlockingWords
        {
            get { return _NonBlockingWords; }
            set { _NonBlockingWords = TestLimits.Texts(value, TestLimits.MaxName); }
        }

        /// <summary>
        /// Name of the verdict line. Default <c>VERDICT</c>. At most 256 characters.
        /// </summary>
        public string? VerdictTag
        {
            get { return _VerdictTag; }
            set { _VerdictTag = TestLimits.Name(value); }
        }

        /// <summary>
        /// Lines a finding may be off. 0 to 1,000. Default 1.
        /// </summary>
        public int? LineTolerance
        {
            get { return _LineTolerance; }
            set { _LineTolerance = Require.Range(value, 0, 1000); }
        }

        /// <summary>
        /// Most lines a finding may name. 1 to 100,000. Default 10.
        /// </summary>
        public int? MaxLineSpan
        {
            get { return _MaxLineSpan; }
            set { _MaxLineSpan = Require.Range(value, 1, 100000); }
        }

        /// <summary>
        /// Wrong findings that are allowed. 0 to 1,000. Default 0.
        /// </summary>
        public int? MaxFalsePositives
        {
            get { return _MaxFalsePositives; }
            set { _MaxFalsePositives = Require.Range(value, 0, 1000); }
        }

        /// <summary>
        /// A finding that names more wrong things than this counts for nothing. 0 to 1,000. Default 2.
        /// </summary>
        public int? MaxUnrelated
        {
            get { return _MaxUnrelated; }
            set { _MaxUnrelated = Require.Range(value, 0, 1000); }
        }
    }
}

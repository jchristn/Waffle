namespace Waffle.Cases
{
    using System.Collections.Generic;
    using Waffle.Exceptions;

    /// <summary>
    /// seededSet: grade the reply as a review. The reply is split into findings, each finding claims at most one seeded
    /// item, and the check reports recall, precision, false positives, locations and the verdict.
    /// </summary>
    public class ReviewSpec
    {
        private ReviewFormatEnum _Format = ReviewFormatEnum.Auto;
        private List<ReviewMeasureEnum> _Scores = new List<ReviewMeasureEnum> { ReviewMeasureEnum.Detection, ReviewMeasureEnum.Precision, ReviewMeasureEnum.Verdict, ReviewMeasureEnum.Location };
        private List<string> _ApproveWords = new List<string> { "APPROVE", "APPROVED", "PASS", "LGTM" };
        private List<string> _RejectWords = new List<string> { "REQUEST_CHANGES", "CHANGES_REQUESTED", "REJECT", "FAIL", "NEEDS_REVISION" };
        private List<string> _NonBlockingWords = new List<string> { "non-blocking", "nonblocking", "optional", "suggestion", "nit", "nitpick", "nits", "info", "praise" };
        private string _VerdictTag = "VERDICT";
        private int _LineTolerance = 1;
        private int _MaxLineSpan = 10;
        private int _MaxFalsePositives = 0;
        private int _MaxUnrelated = 2;

        /// <summary>
        /// How the reply states its findings. Default Auto.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is not defined.</exception>
        public ReviewFormatEnum Format
        {
            get { return _Format; }
            set { _Format = Guard.Known(value); }
        }

        /// <summary>
        /// The measures that count toward the score. The others are reported as informational results. Default: all
        /// four. At least one.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The list is null or empty, or holds an undefined value.</exception>
        public List<ReviewMeasureEnum> Scores
        {
            get { return _Scores; }
            set
            {
                if (value == null || value.Count < 1) throw new WaffleConfigurationException("Scores must name at least one measure.");
                foreach (ReviewMeasureEnum m in value) Guard.Known(m);
                _Scores = new List<ReviewMeasureEnum>(value);
            }
        }

        /// <summary>
        /// Verdict words that accept the change. Case, spaces, hyphens and underscores do not matter. Default APPROVE,
        /// APPROVED, PASS and LGTM. At least one, none blank.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The list is null or empty, or holds a blank word.</exception>
        public List<string> ApproveWords
        {
            get { return _ApproveWords; }
            set { _ApproveWords = Guard.Words(value, 1); }
        }

        /// <summary>
        /// Verdict words that stop the change. Default REQUEST_CHANGES, CHANGES_REQUESTED, REJECT, FAIL and
        /// NEEDS_REVISION. At least one, none blank, and none that is also an approving word.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The list is null or empty, or holds a blank word.</exception>
        public List<string> RejectWords
        {
            get { return _RejectWords; }
            set { _RejectWords = Guard.Words(value, 1); }
        }

        /// <summary>
        /// Words that mark a finding, its severity or its section as not blocking. Such findings are listed but neither
        /// match an item nor count as false. Default: non-blocking, nonblocking, optional, suggestion, nit, nitpick,
        /// nits, info and praise. May be empty; none blank.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The list is null or holds a blank word.</exception>
        public List<string> NonBlockingWords
        {
            get { return _NonBlockingWords; }
            set { _NonBlockingWords = Guard.Words(value, 0); }
        }

        /// <summary>
        /// Name of the verdict property in JSON and of the verdict line in prose ("VERDICT: APPROVE"). Default VERDICT.
        /// Never blank; case does not matter.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is null or blank.</exception>
        public string VerdictTag
        {
            get { return _VerdictTag; }
            set { _VerdictTag = Guard.Text(value); }
        }

        /// <summary>
        /// How many lines before or after a seeded location still count as the right place. Default 1, minimum 0 (exact),
        /// maximum 1000.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is outside the range.</exception>
        public int LineTolerance
        {
            get { return _LineTolerance; }
            set { _LineTolerance = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// The most lines a finding may name and still locate a defect, so that naming a whole file locates nothing. A
        /// seeded location longer than this may be named in full. Default 10, minimum 1, maximum 100,000.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is outside the range.</exception>
        public int MaxLineSpan
        {
            get { return _MaxLineSpan; }
            set { _MaxLineSpan = Guard.Setting(value, 1, 100000); }
        }

        /// <summary>
        /// False findings the precision measure allows. Default 0, minimum 0, maximum 1000.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is outside the range.</exception>
        public int MaxFalsePositives
        {
            get { return _MaxFalsePositives; }
            set { _MaxFalsePositives = Guard.Setting(value, 0, 1000); }
        }

        /// <summary>
        /// How many of the check's distractors (defects the change does not have) one finding may name. A finding that
        /// names more is a list of guesses: it matches nothing and is false. Default 2, minimum 0, maximum 1000.
        /// </summary>
        /// <exception cref="WaffleConfigurationException">The value is outside the range.</exception>
        public int MaxUnrelated
        {
            get { return _MaxUnrelated; }
            set { _MaxUnrelated = Guard.Setting(value, 0, 1000); }
        }
    }
}

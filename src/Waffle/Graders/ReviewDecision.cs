namespace Waffle.Graders
{
    /// <summary>
    /// One match decision of a graded review.
    /// </summary>
    public class ReviewDecision
    {
        private ReviewDecisionEnum _Decision = ReviewDecisionEnum.FalsePositive;
        private int? _Finding = null;
        private int? _StartLine = null;
        private int? _EndLine = null;
        private string _Reason = "";

        /// <summary>
        /// Position of the finding in the reply, counted from 1, or null for a missed defect.
        /// </summary>
        public int? Finding
        {
            get { return _Finding; }
            set { _Finding = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The decision. Default FalsePositive.
        /// </summary>
        public ReviewDecisionEnum Decision
        {
            get { return _Decision; }
            set { _Decision = Guard.Known(value); }
        }

        /// <summary>
        /// Id of the seeded defect, or null when the finding names none.
        /// </summary>
        public string? Item { get; set; }

        /// <summary>
        /// Text of the finding, shortened, or null for a missed defect.
        /// </summary>
        public string? Text { get; set; }

        /// <summary>
        /// File the finding names, or null.
        /// </summary>
        public string? File { get; set; }

        /// <summary>
        /// First line the finding names, or null.
        /// </summary>
        public int? StartLine
        {
            get { return _StartLine; }
            set { _StartLine = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Last line the finding names, or null.
        /// </summary>
        public int? EndLine
        {
            get { return _EndLine; }
            set { _EndLine = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Why, in a few words. Never null.
        /// </summary>
        public string Reason
        {
            get { return _Reason; }
            set { _Reason = value ?? ""; }
        }
    }
}

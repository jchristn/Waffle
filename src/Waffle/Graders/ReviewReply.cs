namespace Waffle.Graders
{
    using System.Collections.Generic;

    /// <summary>
    /// A review read from a reply.
    /// </summary>
    public class ReviewReply
    {
        private List<ReviewFinding> _Findings = new List<ReviewFinding>();

        /// <summary>
        /// Findings in the order of the reply. Never null.
        /// </summary>
        public List<ReviewFinding> Findings
        {
            get { return _Findings; }
            set { _Findings = value ?? new List<ReviewFinding>(); }
        }

        /// <summary>
        /// The verdict as written, or null when there is none.
        /// </summary>
        public string? Verdict { get; set; }

        /// <summary>
        /// True for an approving verdict, false for a rejecting one, null for none, an unknown or a contradictory one.
        /// </summary>
        public bool? Approves { get; set; }

        /// <summary>
        /// Why the reply is not a review, or null when it is one.
        /// </summary>
        public string? Problem { get; set; }
    }
}

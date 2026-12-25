namespace Waffle.Graders
{
    using System.Collections.Generic;

    /// <summary>
    /// The graded review of one change: counts, verdict and every match decision.
    /// </summary>
    public class ReviewOutcome
    {
        private int _Seeded = 0;
        private int _Found = 0;
        private int _Placed = 0;
        private int _Located = 0;
        private int _Findings = 0;
        private int _FalsePositives = 0;
        private int _Duplicates = 0;
        private double? _Recall = null;
        private double? _Precision = null;
        private List<ReviewDecision> _Decisions = new List<ReviewDecision>();

        /// <summary>
        /// Seeded defects in the change; 0 for a clean one. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Seeded
        {
            get { return _Seeded; }
            set { _Seeded = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Seeded defects that a finding of their own names. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Found
        {
            get { return _Found; }
            set { _Found = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Seeded defects whose place is graded. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Placed
        {
            get { return _Placed; }
            set { _Placed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Seeded defects named at the right file and lines. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Located
        {
            get { return _Located; }
            set { _Located = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Blocking findings in the reply. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Findings
        {
            get { return _Findings; }
            set { _Findings = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Findings that name no seeded defect. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int FalsePositives
        {
            get { return _FalsePositives; }
            set { _FalsePositives = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Findings that repeat a defect already claimed. Default 0, minimum 0; lower values become 0.
        /// </summary>
        public int Duplicates
        {
            get { return _Duplicates; }
            set { _Duplicates = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Found divided by Seeded, 0 to 1 (clamped), or null for a clean change.
        /// </summary>
        public double? Recall
        {
            get { return _Recall; }
            set { _Recall = Guard.Fraction(value); }
        }

        /// <summary>
        /// Found divided by Found plus FalsePositives, 0 to 1 (clamped), or null when there is neither.
        /// </summary>
        public double? Precision
        {
            get { return _Precision; }
            set { _Precision = Guard.Fraction(value); }
        }

        /// <summary>
        /// The verdict as written, shortened, or null when there is none.
        /// </summary>
        public string? Verdict { get; set; }

        /// <summary>
        /// True for an approving verdict, false for a rejecting one, null for none, an unknown or a contradictory one.
        /// </summary>
        public bool? Approves { get; set; }

        /// <summary>
        /// Why the reply could not be read as a review, or null when it could.
        /// </summary>
        public string? Problem { get; set; }

        /// <summary>
        /// One decision per finding in the order of the reply, then one per missed defect. Never null.
        /// </summary>
        public List<ReviewDecision> Decisions
        {
            get { return _Decisions; }
            set { _Decisions = value ?? new List<ReviewDecision>(); }
        }
    }
}

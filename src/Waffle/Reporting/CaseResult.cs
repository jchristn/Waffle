namespace Waffle.Reporting
{
    using System.Collections.Generic;

    /// <summary>
    /// All trials of one case.
    /// </summary>
    public class CaseResult
    {
        /// <summary>
        /// Case id.
        /// </summary>
        public string CaseId { get; set; } = "";

        /// <summary>
        /// Template id.
        /// </summary>
        public string Template { get; set; } = "";

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension { get; set; } = "";

        /// <summary>
        /// Sub-dimension id.
        /// </summary>
        public string SubDimension { get; set; } = "";

        /// <summary>
        /// trap, control or standard.
        /// </summary>
        public string Kind { get; set; } = "standard";

        /// <summary>
        /// Variant index.
        /// </summary>
        public int Variant { get; set; } = 0;

        /// <summary>
        /// Paraphrase index.
        /// </summary>
        public int ParaphraseIndex { get; set; } = 0;

        /// <summary>
        /// Parameters.
        /// </summary>
        public Dictionary<string, string> Parameters { get; set; } = new Dictionary<string, string>();

        /// <summary>
        /// graded, notApplicable or notRun.
        /// </summary>
        public string Status { get; set; } = "graded";

        /// <summary>
        /// Why the case is not applicable or not run.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Mean trial score, or null when not graded.
        /// </summary>
        public double? Score { get; set; }

        /// <summary>
        /// Every trial fully passed (pass^k).
        /// </summary>
        public bool PassAll { get; set; } = false;

        /// <summary>
        /// At least one trial fully passed (pass@k).
        /// </summary>
        public bool PassAny { get; set; } = false;

        /// <summary>
        /// Trials.
        /// </summary>
        public List<TrialResult> Trials { get; set; } = new List<TrialResult>();
    }
}

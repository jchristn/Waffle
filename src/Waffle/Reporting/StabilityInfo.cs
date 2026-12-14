namespace Waffle.Reporting
{
    /// <summary>
    /// How stable results are across trials and wordings.
    /// </summary>
    public class StabilityInfo
    {
        /// <summary>
        /// Fraction of cases with two or more trials where every trial got the same score.
        /// </summary>
        public double? TrialAgreement { get; set; }

        /// <summary>
        /// Mean spread (max minus min) between paraphrase means, for templates with paraphrases.
        /// </summary>
        public double? ParaphraseSpread { get; set; }
    }
}

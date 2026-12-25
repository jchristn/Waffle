namespace Waffle.Reporting
{
    /// <summary>
    /// How stable results are across trials and wordings.
    /// </summary>
    public class StabilityInfo
    {
        private double? _TrialAgreement = null;
        private double? _ParaphraseSpread = null;

        /// <summary>
        /// Fraction of cases with two or more trials where every trial got the same score.
        /// </summary>
        public double? TrialAgreement
        {
            get { return _TrialAgreement; }
            set { _TrialAgreement = Guard.Fraction(value); }
        }

        /// <summary>
        /// Mean spread (max minus min) between paraphrase means, for templates with paraphrases.
        /// </summary>
        public double? ParaphraseSpread
        {
            get { return _ParaphraseSpread; }
            set { _ParaphraseSpread = Guard.Fraction(value); }
        }
    }
}

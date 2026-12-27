namespace Waffle
{
    using Waffle.Cases;

    /// <summary>
    /// A case in a run plan.
    /// </summary>
    public class PlannedCase
    {
        private CaseInstance _Case = new CaseInstance();
        private int _EstimatedInputTokens = 0;
        private int _Trials = 0;

        /// <summary>
        /// The case.
        /// </summary>
        public CaseInstance Case
        {
            get { return _Case; }
            set { _Case = value ?? new CaseInstance(); }
        }

        /// <summary>
        /// False when the subject lacks a needed capability or the case exceeds the context limit.
        /// </summary>
        public bool Applicable { get; set; } = true;

        /// <summary>
        /// Why the case is not applicable.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Planned trials, also when the case is not applicable. Default 0.
        /// Minimum 0; lower values are raised to it.
        /// </summary>
        public int Trials
        {
            get { return _Trials; }
            set { _Trials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Estimated input tokens per trial (four characters per token).
        /// </summary>
        public int EstimatedInputTokens
        {
            get { return _EstimatedInputTokens; }
            set { _EstimatedInputTokens = Guard.AtLeastZero(value); }
        }
    }
}

namespace Waffle
{
    using Waffle.Cases;

    /// <summary>
    /// A case in a run plan.
    /// </summary>
    public class PlannedCase
    {
        /// <summary>
        /// The case.
        /// </summary>
        public CaseInstance Case { get; set; } = new CaseInstance();

        /// <summary>
        /// False when the subject lacks a needed capability or the case exceeds the context limit.
        /// </summary>
        public bool Applicable { get; set; } = true;

        /// <summary>
        /// Why the case is not applicable.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// Estimated input tokens per trial (four characters per token).
        /// </summary>
        public int EstimatedInputTokens { get; set; } = 0;
    }
}

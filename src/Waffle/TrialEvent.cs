namespace Waffle
{
    using Waffle.Reporting;

    /// <summary>
    /// An event raised during a run.
    /// </summary>
    public class TrialEvent
    {
        /// <summary>
        /// Case id.
        /// </summary>
        public string CaseId { get; set; } = "";

        /// <summary>
        /// Dimension id.
        /// </summary>
        public string Dimension { get; set; } = "";

        /// <summary>
        /// Trial number.
        /// </summary>
        public int Trial { get; set; } = 1;

        /// <summary>
        /// Trial result, for TrialGraded and Error events.
        /// </summary>
        public TrialResult? Result { get; set; }

        /// <summary>
        /// Retry or error message, no secrets.
        /// </summary>
        public string? Message { get; set; }
    }
}

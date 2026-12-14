namespace Waffle.Reporting
{
    using Waffle.Execution;

    /// <summary>
    /// A retained transcript.
    /// </summary>
    public class TranscriptRecord
    {
        /// <summary>
        /// Case id.
        /// </summary>
        public string CaseId { get; set; } = "";

        /// <summary>
        /// Trial number.
        /// </summary>
        public int Trial { get; set; } = 1;

        /// <summary>
        /// Transcript.
        /// </summary>
        public TrialTranscript Transcript { get; set; } = new TrialTranscript();
    }
}

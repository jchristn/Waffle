namespace Waffle.Reporting
{
    /// <summary>
    /// How much of the raw exchange a report keeps.
    /// </summary>
    public enum TranscriptRetentionEnum
    {
        /// <summary>
        /// No transcripts.
        /// </summary>
        None,

        /// <summary>
        /// Transcripts of trials that did not fully pass (default).
        /// </summary>
        Failed,

        /// <summary>
        /// Every transcript. Needed by replay.
        /// </summary>
        All
    }
}

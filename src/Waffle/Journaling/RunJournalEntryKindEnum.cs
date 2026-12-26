namespace Waffle.Journaling
{
    /// <summary>
    /// What a journal entry records.
    /// </summary>
    public enum RunJournalEntryKindEnum
    {
        /// <summary>
        /// The plan of the run. Always the first entry.
        /// </summary>
        Plan,

        /// <summary>
        /// One request to the subject has ended. Holds its usage, so that a trial that never finished still counts.
        /// </summary>
        Attempt,

        /// <summary>
        /// A trial has finished, with its result.
        /// </summary>
        Trial,

        /// <summary>
        /// The subject turned out not to support tool calling, so cases that need tools do not apply.
        /// </summary>
        ToolsUnsupported,

        /// <summary>
        /// The run was resumed.
        /// </summary>
        Resumed,

        /// <summary>
        /// The run ended and its report was built. A run that ended before every trial had finished can still be resumed.
        /// </summary>
        Ended,

        /// <summary>
        /// The performance step ended. A complete result is not measured again when the run is resumed. An incomplete one is,
        /// unless the limits leave nothing for it, and what it used still counts toward them.
        /// </summary>
        Performance,

        /// <summary>
        /// What the judge used for a trial that was cut off while it was graded, so that it still counts.
        /// </summary>
        Judging
    }
}

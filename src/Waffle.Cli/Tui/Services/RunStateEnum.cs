namespace Waffle.Cli.Tui.Services
{
    /// <summary>
    /// State of a run in the TUI's run queue.
    /// </summary>
    public enum RunStateEnum
    {
        /// <summary>
        /// Waiting for a free slot.
        /// </summary>
        Queued,

        /// <summary>
        /// Running.
        /// </summary>
        Running,

        /// <summary>
        /// Finished with a report (complete or incomplete).
        /// </summary>
        Completed,

        /// <summary>
        /// Stopped by an error before a report was written.
        /// </summary>
        Failed,

        /// <summary>
        /// Canceled by the user. A run canceled while running still writes its partial report.
        /// </summary>
        Canceled
    }
}

namespace Waffle.Telemetry
{
    /// <summary>
    /// How the work described by a record ended.
    /// </summary>
    public enum TelemetryStatusEnum
    {
        /// <summary>
        /// Not finished. A later record with the same id replaces this one.
        /// </summary>
        Running,

        /// <summary>
        /// Worked. A trial or check with this status passed.
        /// </summary>
        Ok,

        /// <summary>
        /// The work was done, and the result was a failure. A trial or check with this status did not pass.
        /// </summary>
        Failed,

        /// <summary>
        /// The work could not be done.
        /// </summary>
        Error,

        /// <summary>
        /// A time limit ended the work.
        /// </summary>
        TimedOut,

        /// <summary>
        /// The run was canceled.
        /// </summary>
        Canceled,

        /// <summary>
        /// The work was not needed or not applicable.
        /// </summary>
        Skipped,

        /// <summary>
        /// No result could be reached.
        /// </summary>
        NotGraded,

        /// <summary>
        /// The trace ends before the work did. Only readers set this status.
        /// </summary>
        Interrupted
    }
}

namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// State of a run.
    /// </summary>
    public enum RunStateEnum
    {
        /// <summary>
        /// Waiting for a free slot.
        /// </summary>
        Queued,

        /// <summary>
        /// Waiting for a runner to connect.
        /// </summary>
        WaitingForRunner,

        /// <summary>
        /// Running.
        /// </summary>
        Running,

        /// <summary>
        /// Finishing active trials before a pause.
        /// </summary>
        Pausing,

        /// <summary>
        /// Paused.
        /// </summary>
        Paused,

        /// <summary>
        /// Stopping.
        /// </summary>
        Cancelling,

        /// <summary>
        /// Finished.
        /// </summary>
        Completed,

        /// <summary>
        /// Stopped early by a limit; the results are partial.
        /// </summary>
        Incomplete,

        /// <summary>
        /// Stopped by an error.
        /// </summary>
        Failed,

        /// <summary>
        /// Cancelled by a user.
        /// </summary>
        Cancelled
    }
}

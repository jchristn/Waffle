namespace Waffle.Server.Core.Enums
{
    /// <summary>
    /// State of a job.
    /// </summary>
    public enum JobStateEnum
    {
        /// <summary>
        /// Waiting.
        /// </summary>
        Queued,

        /// <summary>
        /// Running.
        /// </summary>
        Running,

        /// <summary>
        /// Finished.
        /// </summary>
        Completed,

        /// <summary>
        /// Gave up after its last attempt.
        /// </summary>
        Failed,

        /// <summary>
        /// Cancelled.
        /// </summary>
        Cancelled
    }
}

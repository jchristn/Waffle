namespace Waffle.Runner.Logging
{
    /// <summary>
    /// Importance of a log line.
    /// </summary>
    public enum RunnerLogLevelEnum
    {
        /// <summary>
        /// Detail for finding a fault.
        /// </summary>
        Debug,

        /// <summary>
        /// Normal events.
        /// </summary>
        Info,

        /// <summary>
        /// Something needs attention but work goes on.
        /// </summary>
        Warning,

        /// <summary>
        /// Work was lost or could not be done.
        /// </summary>
        Error
    }
}

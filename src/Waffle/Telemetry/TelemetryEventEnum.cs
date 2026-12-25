namespace Waffle.Telemetry
{
    /// <summary>
    /// Kinds of event.
    /// </summary>
    public enum TelemetryEventEnum
    {
        /// <summary>
        /// An attempt failed and is repeated.
        /// </summary>
        Retry,

        /// <summary>
        /// A limit was reached.
        /// </summary>
        Limit,

        /// <summary>
        /// Work was paused.
        /// </summary>
        Pause,

        /// <summary>
        /// A warning.
        /// </summary>
        Warning,

        /// <summary>
        /// An error.
        /// </summary>
        Error,

        /// <summary>
        /// The link to a server was lost.
        /// </summary>
        LinkLost,

        /// <summary>
        /// An earlier run was continued.
        /// </summary>
        Resumed
    }
}

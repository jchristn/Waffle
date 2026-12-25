namespace Waffle.Telemetry
{
    /// <summary>
    /// What was done after an attempt.
    /// </summary>
    public enum TelemetryRetryEnum
    {
        /// <summary>
        /// It worked, so there was nothing to repeat.
        /// </summary>
        None,

        /// <summary>
        /// It is repeated.
        /// </summary>
        Retried,

        /// <summary>
        /// The failure was worth a retry, but none were left.
        /// </summary>
        Exhausted,

        /// <summary>
        /// A retry would not help.
        /// </summary>
        NotRetryable,

        /// <summary>
        /// The run was canceled.
        /// </summary>
        Canceled
    }
}

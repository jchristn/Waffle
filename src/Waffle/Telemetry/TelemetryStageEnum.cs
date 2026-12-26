namespace Waffle.Telemetry
{
    /// <summary>
    /// Stages of a trial.
    /// </summary>
    public enum TelemetryStageEnum
    {
        /// <summary>
        /// Waiting for a place.
        /// </summary>
        Queued,

        /// <summary>
        /// Preparing.
        /// </summary>
        Setup,

        /// <summary>
        /// Time the model took to respond, waits inside Waffle left out.
        /// </summary>
        Model,

        /// <summary>
        /// Running tool calls.
        /// </summary>
        Tool,

        /// <summary>
        /// Running commands.
        /// </summary>
        Workspace,

        /// <summary>
        /// Grading, the judge included.
        /// </summary>
        Grading,

        /// <summary>
        /// Cleaning up.
        /// </summary>
        Cleanup,

        /// <summary>
        /// Requests held back by Waffle: for the request rate, for a place among all requests, or for room in a budget.
        /// </summary>
        RequestWait,

        /// <summary>
        /// Pauses between a failed attempt and the next one.
        /// </summary>
        RetryWait
    }
}

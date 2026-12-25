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
        /// Waiting for the model.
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
        Cleanup
    }
}

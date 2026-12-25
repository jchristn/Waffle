namespace Waffle.Telemetry
{
    /// <summary>
    /// How much is recorded.
    /// </summary>
    public enum TelemetryLevelEnum
    {
        /// <summary>
        /// Totals, status and scores.
        /// </summary>
        Summary,

        /// <summary>
        /// All timing, usage, status and checks. Content follows the transcript setting.
        /// </summary>
        Standard,

        /// <summary>
        /// Everything, with request and response bodies, stream timing, output and file changes.
        /// </summary>
        Full
    }
}

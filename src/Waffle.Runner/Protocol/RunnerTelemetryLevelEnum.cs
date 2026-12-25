namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// How much telemetry a run records. The order matters: a higher value records more.
    /// </summary>
    [JsonConverter(typeof(RunnerEnumConverter<RunnerTelemetryLevelEnum>))]
    public enum RunnerTelemetryLevelEnum
    {
        /// <summary>
        /// Totals, status and scores.
        /// </summary>
        Summary,

        /// <summary>
        /// Timing, usage, status and checks.
        /// </summary>
        Standard,

        /// <summary>
        /// Everything, including content.
        /// </summary>
        Full
    }
}

namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// How a run ended.
    /// </summary>
    [JsonConverter(typeof(RunnerEnumConverter<RunnerRunOutcomeEnum>))]
    public enum RunnerRunOutcomeEnum
    {
        /// <summary>
        /// Every trial ran.
        /// </summary>
        Completed,

        /// <summary>
        /// The run ended early or had too many errors. There may be a partial report.
        /// </summary>
        Incomplete,

        /// <summary>
        /// The run could not be carried out.
        /// </summary>
        Failed,

        /// <summary>
        /// The run was cancelled. There may be a partial report.
        /// </summary>
        Cancelled
    }
}

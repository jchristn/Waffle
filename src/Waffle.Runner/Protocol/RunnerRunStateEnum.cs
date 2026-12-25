namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// State of a run that has not ended.
    /// </summary>
    [JsonConverter(typeof(RunnerEnumConverter<RunnerRunStateEnum>))]
    public enum RunnerRunStateEnum
    {
        /// <summary>
        /// Stored, not started.
        /// </summary>
        Accepted,

        /// <summary>
        /// Trials are running.
        /// </summary>
        Running,

        /// <summary>
        /// Active trials are finishing; no new ones start.
        /// </summary>
        Pausing,

        /// <summary>
        /// Nothing is running until the run is resumed.
        /// </summary>
        Paused,

        /// <summary>
        /// The run is stopping.
        /// </summary>
        Cancelling,

        /// <summary>
        /// The runner restarted and needs the offer again, because it held a key in memory only.
        /// </summary>
        WaitingForSecret
    }
}

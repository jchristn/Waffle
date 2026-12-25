namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// How a model is reached.
    /// </summary>
    [JsonConverter(typeof(RunnerEnumConverter<RunnerAccessEnum>))]
    public enum RunnerAccessEnum
    {
        /// <summary>
        /// An HTTP endpoint.
        /// </summary>
        Api,

        /// <summary>
        /// An agent harness installed on the runner.
        /// </summary>
        Harness,

        /// <summary>
        /// A command defined on the runner.
        /// </summary>
        Command
    }
}

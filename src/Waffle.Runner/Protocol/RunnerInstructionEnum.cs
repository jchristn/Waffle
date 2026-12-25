namespace Waffle.Runner.Protocol
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// What the runner must do with a run it holds.
    /// </summary>
    [JsonConverter(typeof(RunnerEnumConverter<RunnerInstructionEnum>))]
    public enum RunnerInstructionEnum
    {
        /// <summary>
        /// Carry on. A run that was paused resumes.
        /// </summary>
        Continue,

        /// <summary>
        /// Pause the run, or leave it paused.
        /// </summary>
        Pause,

        /// <summary>
        /// Cancel the run and deliver what there is.
        /// </summary>
        Cancel,

        /// <summary>
        /// Stop the run and delete its messages: the lease is no longer valid or the server does not know the run.
        /// </summary>
        Discard
    }
}

namespace Waffle.Packs
{
    using System.Text.Json.Serialization;

    /// <summary>
    /// Outcomes of a task. Only passed and failed count in a pass rate.
    /// </summary>
    [JsonConverter(typeof(TaskOutcomeConverter))]
    public enum TaskOutcomeEnum
    {
        /// <summary>
        /// The grader accepted the work.
        /// </summary>
        Passed,

        /// <summary>
        /// The grader rejected the work, or the subject ran out of time.
        /// </summary>
        Failed,

        /// <summary>
        /// The task could not be tried: a tool is missing, the fixture is broken or the subject did not work.
        /// </summary>
        CouldNotRun,

        /// <summary>
        /// The task needs a judge and there was none, or it gave no verdict.
        /// </summary>
        NotGraded
    }
}

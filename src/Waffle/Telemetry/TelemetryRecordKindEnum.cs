namespace Waffle.Telemetry
{
    /// <summary>
    /// Kinds of telemetry record.
    /// </summary>
    public enum TelemetryRecordKindEnum
    {
        /// <summary>
        /// A run.
        /// </summary>
        Run,

        /// <summary>
        /// A step of a run.
        /// </summary>
        Phase,

        /// <summary>
        /// A generated case.
        /// </summary>
        Case,

        /// <summary>
        /// One attempt at a case.
        /// </summary>
        Trial,

        /// <summary>
        /// A conversation of a trial.
        /// </summary>
        Session,

        /// <summary>
        /// A user message and the work done to answer it.
        /// </summary>
        Turn,

        /// <summary>
        /// A logical request.
        /// </summary>
        Request,

        /// <summary>
        /// One attempt to send a request.
        /// </summary>
        Attempt,

        /// <summary>
        /// A tool call.
        /// </summary>
        ToolCall,

        /// <summary>
        /// A command run in a workspace.
        /// </summary>
        WorkspaceCommand,

        /// <summary>
        /// A changed file.
        /// </summary>
        FileChange,

        /// <summary>
        /// An episode of an agent harness.
        /// </summary>
        Harness,

        /// <summary>
        /// One event of a harness.
        /// </summary>
        HarnessEvent,

        /// <summary>
        /// A check.
        /// </summary>
        Check,

        /// <summary>
        /// A verdict of a judge.
        /// </summary>
        JudgeVote,

        /// <summary>
        /// A measured request of a performance probe.
        /// </summary>
        PerformanceSample,

        /// <summary>
        /// Something that happened at a point in time.
        /// </summary>
        Event,

        /// <summary>
        /// How a score was reached.
        /// </summary>
        Scoring
    }
}

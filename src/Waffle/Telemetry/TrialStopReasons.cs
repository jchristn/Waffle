namespace Waffle.Telemetry
{
    using System.Collections.Generic;

    /// <summary>
    /// Codes that say why a trial ended early.
    /// </summary>
    public static class TrialStopReasons
    {
        /// <summary>
        /// The trial reached its time limit, the setting <c>trialTimeoutSeconds</c>.
        /// </summary>
        public const string TrialTimeout = "trialTimeoutSeconds";

        /// <summary>
        /// The model called tools until the limit, the setting <c>maxToolIterations</c>.
        /// </summary>
        public const string ToolIterations = "maxToolIterations";

        /// <summary>
        /// The run was stopped while the trial was under way.
        /// </summary>
        public const string RunStopped = "runStopped";

        /// <summary>
        /// The trial needs tools, which the model does not support.
        /// </summary>
        public const string ToolsUnsupported = "toolsUnsupported";

        /// <summary>
        /// The endpoint read only a part of the prompt, so the trial has no grade.
        /// </summary>
        public const string PromptCut = "promptCut";

        /// <summary>
        /// Every code.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { TrialTimeout, ToolIterations, RunStopped, ToolsUnsupported, PromptCut };
    }
}

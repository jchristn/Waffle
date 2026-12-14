namespace Waffle.Subjects.Harness
{
    using System.Collections.Generic;

    /// <summary>
    /// What an adapter needs to build a harness command line for one episode.
    /// </summary>
    public class HarnessInvocation
    {
        /// <summary>
        /// Model name, or empty to use the harness default.
        /// </summary>
        public string Model { get; set; } = "";

        /// <summary>
        /// Reasoning effort (low, medium, high), or null.
        /// </summary>
        public string? ReasoningEffort { get; set; } = null;

        /// <summary>
        /// Path of the prompt file when the adapter takes the prompt from a file, otherwise null (prompt on stdin).
        /// </summary>
        public string? PromptFile { get; set; } = null;

        /// <summary>
        /// True to continue the previous episode in the same sandbox.
        /// </summary>
        public bool Resume { get; set; } = false;

        /// <summary>
        /// Sandbox folder (the working directory).
        /// </summary>
        public string SandboxDirectory { get; set; } = "";

        /// <summary>
        /// Extra literal arguments from the options, appended last.
        /// </summary>
        public List<string> ExtraArguments { get; set; } = new List<string>();
    }
}

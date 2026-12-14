namespace Waffle.Subjects
{
    /// <summary>
    /// What a subject can do.
    /// </summary>
    public class SubjectCapabilities
    {
        /// <summary>
        /// Supports conversations with more than one user turn.
        /// </summary>
        public bool MultiTurn { get; set; } = true;

        /// <summary>
        /// Supports native tool calling against simulated in-memory tools.
        /// </summary>
        public bool SimulatedTools { get; set; } = false;

        /// <summary>
        /// Runs real tools in a sandbox folder (agent harnesses).
        /// </summary>
        public bool SandboxTools { get; set; } = false;

        /// <summary>
        /// Reports token usage.
        /// </summary>
        public bool TokenUsage { get; set; } = false;
    }
}

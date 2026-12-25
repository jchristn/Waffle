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

        /// <summary>
        /// Whether the subject accepts temperature and top-p. Default true. When false, Waffle leaves out the
        /// temperature it would choose itself, for example in the judge; a value the user sets is still sent.
        /// </summary>
        public bool Sampling { get; set; } = true;

        /// <summary>
        /// Whether the subject applies the attempt time limit of a request itself. Default false, in which case Waffle cancels
        /// an attempt that takes too long.
        /// </summary>
        public bool AttemptTimeout { get; set; } = false;
    }
}

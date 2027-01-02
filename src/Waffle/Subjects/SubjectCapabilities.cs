namespace Waffle.Subjects
{
    /// <summary>
    /// What a subject can do.
    /// </summary>
    public class SubjectCapabilities
    {
        private int? _DefaultMaxOutputTokens = null;

        /// <summary>
        /// Supports conversations with more than one user turn.
        /// </summary>
        public bool MultiTurn { get; set; } = true;

        /// <summary>
        /// Takes the earlier messages of a conversation from each request, so that they can hold replies that the model did not write.
        /// Default true. False for a subject that keeps its own conversation, such as an agent harness, or reads the last message only.
        /// </summary>
        public bool GivenReplies { get; set; } = true;

        /// <summary>
        /// Supports native tool calling against simulated in-memory tools.
        /// </summary>
        public bool SimulatedTools { get; set; } = false;

        /// <summary>
        /// Runs real tools in a sandbox folder (agent harnesses).
        /// </summary>
        public bool SandboxTools { get; set; } = false;

        /// <summary>
        /// Whether the episodes of a subject with sandbox tools can use the MCP server in EpisodeRequest.ToolServer, and use no
        /// other tools while one is given. Cases that need simulated tools then run through it. Default false.
        /// </summary>
        public bool ToolServer { get; set; } = false;

        /// <summary>
        /// Reports token usage.
        /// </summary>
        public bool TokenUsage { get; set; } = false;

        /// <summary>
        /// Whether the reported input tokens include those read from and written to a prompt cache. Default true, as OpenAI
        /// counts. False when they come on top, as Anthropic counts; performance results then add them.
        /// </summary>
        public bool InputIncludesCached { get; set; } = true;

        /// <summary>
        /// Whether the reported output tokens include the reasoning tokens. Default true, as OpenAI and Anthropic count. False
        /// when they come on top, as Gemini counts; performance results then add them.
        /// </summary>
        public bool OutputIncludesReasoning { get; set; } = true;

        /// <summary>
        /// Whether the subject accepts temperature and top-p. Default true. When false, Waffle leaves out the
        /// temperature it would choose itself, for example in the judge; a value the user sets is still sent.
        /// </summary>
        public bool Sampling { get; set; } = true;

        /// <summary>
        /// Whether the subject passes the sampling seed of a request on to its model. Default true. When false, a run that sets
        /// one gets a warning, because its answers can differ from run to run. A provider may still treat a seed as a hint.
        /// </summary>
        public bool SamplingSeed { get; set; } = true;

        /// <summary>
        /// Whether the subject applies the attempt time limit of a request itself. Default false, in which case Waffle cancels
        /// an attempt that takes too long.
        /// </summary>
        public bool AttemptTimeout { get; set; } = false;

        /// <summary>
        /// Output limit the subject sends when a request sets none, or null (the default) when it sends none. Token budgets
        /// reserve this much; without it they use an estimate.
        /// Minimum 1.
        /// </summary>
        /// <exception cref="System.ArgumentOutOfRangeException">Less than 1.</exception>
        public int? DefaultMaxOutputTokens
        {
            get { return _DefaultMaxOutputTokens; }
            set { _DefaultMaxOutputTokens = Guard.Range(value, 1, System.Int32.MaxValue); }
        }
    }
}

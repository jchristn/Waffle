namespace Waffle.Cases
{
    /// <summary>
    /// A capability a case needs from the subject or the run.
    /// </summary>
    public enum RequirementEnum
    {
        /// <summary>
        /// A single text exchange. Every subject supports it.
        /// </summary>
        Text,

        /// <summary>
        /// More than one user turn in the same conversation.
        /// </summary>
        MultiTurn,

        /// <summary>
        /// Tool use, either simulated in memory (API subjects) or real in a sandbox (harness subjects).
        /// </summary>
        Tools,

        /// <summary>
        /// Simulated in-memory tools only, because the checks need the exact tool calls: API subjects with tool calling, and harnesses
        /// that take the tools from an MCP server.
        /// </summary>
        SimulatedTools,

        /// <summary>
        /// A judge model for rubric checks.
        /// </summary>
        Judge
    }
}

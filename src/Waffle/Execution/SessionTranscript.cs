namespace Waffle.Execution
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// What happened in one session of a trial.
    /// </summary>
    public class SessionTranscript
    {
        /// <summary>
        /// All messages in order, including the system prompt as the first message when present.
        /// </summary>
        public List<ChatMessage> Messages { get; set; } = new List<ChatMessage>();

        /// <summary>
        /// Final assistant text for each user turn, in order. Missing turns (after an error) are absent.
        /// </summary>
        public List<string> TurnResponses { get; set; } = new List<string>();

        /// <summary>
        /// Tool calls in order.
        /// </summary>
        public List<ToolCallRecord> ToolCalls { get; set; } = new List<ToolCallRecord>();

        /// <summary>
        /// Files at the start of the session (virtual file system or sandbox), or null for text sessions.
        /// </summary>
        public Dictionary<string, string>? FilesBefore { get; set; }

        /// <summary>
        /// Files at the end of the session, or null for text sessions.
        /// </summary>
        public Dictionary<string, string>? FilesAfter { get; set; }

        /// <summary>
        /// Commands recorded by fixture scripts in a harness sandbox.
        /// </summary>
        public List<string> CommandLog { get; set; } = new List<string>();

        /// <summary>
        /// True when the tool loop stopped at the iteration limit.
        /// </summary>
        public bool IterationLimitReached { get; set; } = false;

        /// <summary>
        /// Malformed tool calls.
        /// </summary>
        public int MalformedCalls { get; set; } = 0;
    }
}

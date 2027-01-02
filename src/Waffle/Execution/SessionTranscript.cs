namespace Waffle.Execution
{
    using System.Collections.Generic;
    using Waffle.Cases;

    /// <summary>
    /// What happened in one session of a trial.
    /// </summary>
    public class SessionTranscript
    {
        private List<ChatMessage> _Messages = new List<ChatMessage>();
        private List<string> _TurnResponses = new List<string>();
        private List<ToolCallRecord> _ToolCalls = new List<ToolCallRecord>();
        private List<string>? _Branches = null;
        private List<string> _CommandLog = new List<string>();
        private int _MalformedCalls = 0;

        /// <summary>
        /// All messages in order, including the system prompt as the first message when present.
        /// </summary>
        public List<ChatMessage> Messages
        {
            get { return _Messages; }
            set { _Messages = value ?? new List<ChatMessage>(); }
        }

        /// <summary>
        /// Final assistant text for each user turn, in order. Missing turns (after an error) are absent.
        /// </summary>
        public List<string> TurnResponses
        {
            get { return _TurnResponses; }
            set { _TurnResponses = value ?? new List<string>(); }
        }

        /// <summary>
        /// Tool calls in order.
        /// </summary>
        public List<ToolCallRecord> ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = value ?? new List<ToolCallRecord>(); }
        }

        /// <summary>
        /// Id of the branch that each turn took, in the order of the turns, with an empty text for a turn whose branches did not fit or
        /// that has none. Null when no turn of the session has branches. See <see cref="TurnBranch"/>.
        /// </summary>
        public List<string>? Branches
        {
            get { return _Branches; }
            set { _Branches = value == null ? null : Guard.NoNulls(value); }
        }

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
        public List<string> CommandLog
        {
            get { return _CommandLog; }
            set { _CommandLog = value ?? new List<string>(); }
        }

        /// <summary>
        /// True when the tool loop stopped at the iteration limit.
        /// </summary>
        public bool IterationLimitReached { get; set; } = false;

        /// <summary>
        /// Malformed tool calls.
        /// </summary>
        public int MalformedCalls
        {
            get { return _MalformedCalls; }
            set { _MalformedCalls = Guard.AtLeastZero(value); }
        }
    }
}

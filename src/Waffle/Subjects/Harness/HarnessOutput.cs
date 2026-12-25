namespace Waffle.Subjects.Harness
{
    using Waffle.Subjects;

    /// <summary>
    /// What an adapter read from a harness's output.
    /// </summary>
    public class HarnessOutput
    {
        private string _FinalMessage = "";
        private long? _Turns = null;
        private long? _ToolCalls = null;
        private decimal? _CostUsd = null;

        /// <summary>
        /// The agent's final message. Never null.
        /// </summary>
        public string FinalMessage
        {
            get { return _FinalMessage; }
            set { _FinalMessage = value ?? ""; }
        }

        /// <summary>
        /// Token usage, or null when the harness does not report it.
        /// </summary>
        public TokenUsage? Usage { get; set; } = null;

        /// <summary>
        /// Model reported by the harness, or null.
        /// </summary>
        public string? ServedModel { get; set; } = null;

        /// <summary>
        /// The harness's id for its session, or null. Any value is valid.
        /// </summary>
        public string? SessionId { get; set; }

        /// <summary>
        /// Turns the harness reported, or null. Minimum 0. Lower values are raised.
        /// </summary>
        public long? Turns
        {
            get { return _Turns; }
            set { _Turns = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Tool calls the harness reported, or null. Minimum 0. Lower values are raised.
        /// </summary>
        public long? ToolCalls
        {
            get { return _ToolCalls; }
            set { _ToolCalls = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost in US dollars the harness reported, or null. Minimum 0. Lower values are raised.
        /// </summary>
        public decimal? CostUsd
        {
            get { return _CostUsd; }
            set { _CostUsd = Guard.AtLeastZero(value); }
        }
    }
}

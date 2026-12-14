namespace Waffle.Execution
{
    using Waffle.Cases;

    /// <summary>
    /// Where a request sits within a known case: which case, session, turn and tool step.
    /// </summary>
    public class ReferenceLookup
    {
        /// <summary>
        /// The case.
        /// </summary>
        public CaseInstance Case { get; set; } = new CaseInstance();

        /// <summary>
        /// Zero-based session index.
        /// </summary>
        public int SessionIndex { get; set; } = 0;

        /// <summary>
        /// Zero-based turn index (number of user messages minus one).
        /// </summary>
        public int TurnIndex { get; set; } = 0;

        /// <summary>
        /// Zero-based tool step within the turn (assistant messages since the last user message).
        /// </summary>
        public int Step { get; set; } = 0;

        /// <summary>
        /// The turn script.
        /// </summary>
        public TurnScript Turn { get; set; } = new TurnScript();
    }
}

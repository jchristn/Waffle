namespace Waffle.Execution
{
    using Waffle.Cases;

    /// <summary>
    /// Where a request sits within a known case: which case, session, turn and tool step.
    /// </summary>
    public class ReferenceLookup
    {
        private CaseInstance _Case = new CaseInstance();
        private int _SessionIndex = 0;
        private int _TurnIndex = 0;
        private int _Step = 0;
        private TurnScript _Turn = new TurnScript();

        /// <summary>
        /// The case.
        /// </summary>
        public CaseInstance Case
        {
            get { return _Case; }
            set { _Case = value ?? new CaseInstance(); }
        }

        /// <summary>
        /// Zero-based session index.
        /// </summary>
        public int SessionIndex
        {
            get { return _SessionIndex; }
            set { _SessionIndex = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Zero-based turn index (number of user messages minus one).
        /// </summary>
        public int TurnIndex
        {
            get { return _TurnIndex; }
            set { _TurnIndex = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Zero-based tool step within the turn (assistant messages since the last user message).
        /// </summary>
        public int Step
        {
            get { return _Step; }
            set { _Step = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The turn script: the branch whose words the user said, when the turn has branches.
        /// </summary>
        public TurnScript Turn
        {
            get { return _Turn; }
            set { _Turn = value ?? new TurnScript(); }
        }
    }
}

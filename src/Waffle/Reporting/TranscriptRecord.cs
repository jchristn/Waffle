namespace Waffle.Reporting
{
    using Waffle.Execution;

    /// <summary>
    /// A retained transcript.
    /// </summary>
    public class TranscriptRecord
    {
        private string _CaseId = "";
        private int _Trial = 1;
        private TrialTranscript _Transcript = new TrialTranscript();

        /// <summary>
        /// Case id.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Trial number.
        /// </summary>
        public int Trial
        {
            get { return _Trial; }
            set { _Trial = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Transcript.
        /// </summary>
        public TrialTranscript Transcript
        {
            get { return _Transcript; }
            set { _Transcript = value ?? new TrialTranscript(); }
        }
    }
}

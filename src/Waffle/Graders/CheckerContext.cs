namespace Waffle.Graders
{
    using System;
    using Waffle.Cases;
    using Waffle.Execution;

    /// <summary>
    /// Input to a named checker.
    /// </summary>
    public class CheckerContext
    {
        private CaseInstance _Case = new CaseInstance();
        private CheckSpec _Check = new CheckSpec();
        private string _Response = "";
        private SessionTranscript _Session = new SessionTranscript();
        private TrialTranscript _Transcript = new TrialTranscript();
        private PhraseBook _Phrases = new PhraseBook();

        /// <summary>
        /// The case. Never null.
        /// </summary>
        public CaseInstance Case
        {
            get { return _Case; }
            set { _Case = value ?? new CaseInstance(); }
        }

        /// <summary>
        /// The check spec that named the checker. Never null.
        /// </summary>
        public CheckSpec Check
        {
            get { return _Check; }
            set { _Check = value ?? new CheckSpec(); }
        }

        /// <summary>
        /// The response text selected by the check's session and turn. Never null.
        /// </summary>
        public string Response
        {
            get { return _Response; }
            set { _Response = value ?? ""; }
        }

        /// <summary>
        /// The session transcript the check reads. Never null.
        /// </summary>
        public SessionTranscript Session
        {
            get { return _Session; }
            set { _Session = value ?? new SessionTranscript(); }
        }

        /// <summary>
        /// Every conversation of the trial, for a check that compares several. Never null.
        /// </summary>
        public TrialTranscript Transcript
        {
            get { return _Transcript; }
            set { _Transcript = value ?? new TrialTranscript(); }
        }

        /// <summary>
        /// Phrase lists. Never null.
        /// </summary>
        public PhraseBook Phrases
        {
            get { return _Phrases; }
            set { _Phrases = value ?? new PhraseBook(); }
        }
    }
}

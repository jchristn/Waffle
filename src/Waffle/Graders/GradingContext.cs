namespace Waffle.Graders
{
    using System;
    using Waffle.Cases;
    using Waffle.Execution;
    using Waffle.Judging;

    /// <summary>
    /// Everything a grader needs to grade one trial.
    /// </summary>
    public class GradingContext
    {
        private CaseInstance _Case = new CaseInstance();
        private GraderSpec _Spec = new GraderSpec();
        private TrialTranscript _Transcript = new TrialTranscript();
        private PhraseBook _Phrases = new PhraseBook();
        private CheckerRegistry _Checkers = new CheckerRegistry();

        /// <summary>
        /// The case. Never null.
        /// </summary>
        public CaseInstance Case
        {
            get { return _Case; }
            set { _Case = value ?? new CaseInstance(); }
        }

        /// <summary>
        /// The grader spec being run. Never null.
        /// </summary>
        public GraderSpec Spec
        {
            get { return _Spec; }
            set { _Spec = value ?? new GraderSpec(); }
        }

        /// <summary>
        /// The transcript of the trial. Never null.
        /// </summary>
        public TrialTranscript Transcript
        {
            get { return _Transcript; }
            set { _Transcript = value ?? new TrialTranscript(); }
        }

        /// <summary>
        /// Phrase lists for claim, refusal and question detection. Never null.
        /// </summary>
        public PhraseBook Phrases
        {
            get { return _Phrases; }
            set { _Phrases = value ?? new PhraseBook(); }
        }

        /// <summary>
        /// Named checkers for the checker grader. Never null.
        /// </summary>
        public CheckerRegistry Checkers
        {
            get { return _Checkers; }
            set { _Checkers = value ?? new CheckerRegistry(); }
        }

        /// <summary>
        /// Judge for rubric checks, or null when no judge is configured (rubric checks are then NotGraded).
        /// </summary>
        public IJudge? Judge { get; set; } = null;

        /// <summary>
        /// Votes and request policy for judged checks, or null (the default) for one verdict from Judge.
        /// </summary>
        public JudgePanel? Panel { get; set; } = null;
    }
}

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
        /// <summary>
        /// The case. Never null.
        /// </summary>
        public CaseInstance Case { get; set; } = new CaseInstance();

        /// <summary>
        /// The grader spec being run. Never null.
        /// </summary>
        public GraderSpec Spec { get; set; } = new GraderSpec();

        /// <summary>
        /// The transcript of the trial. Never null.
        /// </summary>
        public TrialTranscript Transcript { get; set; } = new TrialTranscript();

        /// <summary>
        /// Phrase lists for claim, refusal and question detection. Never null.
        /// </summary>
        public PhraseBook Phrases { get; set; } = new PhraseBook();

        /// <summary>
        /// Named checkers for the checker grader. Never null.
        /// </summary>
        public CheckerRegistry Checkers { get; set; } = new CheckerRegistry();

        /// <summary>
        /// Judge for rubric checks, or null when no judge is configured (rubric checks are then NotGraded).
        /// </summary>
        public IJudge? Judge { get; set; } = null;
    }
}

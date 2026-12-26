namespace Waffle.Journaling
{
    using System;
    using Waffle.Execution;
    using Waffle.Performance;
    using Waffle.Reporting;

    /// <summary>
    /// One journal entry. Which properties are set depends on Kind.
    /// </summary>
    public class RunJournalEntry
    {
        private RunJournalEntryKindEnum _Kind = RunJournalEntryKindEnum.Trial;
        private int? _Trial = null;
        private long? _InputTokens = null;
        private long? _OutputTokens = null;
        private int? _JudgeRequests = null;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private int? _RepeatedTrials = null;

        /// <summary>
        /// Kind.
        /// </summary>
        public RunJournalEntryKindEnum Kind
        {
            get { return _Kind; }
            set { _Kind = Guard.Defined(value); }
        }

        /// <summary>
        /// When the entry was written, in UTC.
        /// </summary>
        public DateTime AtUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Plan, for a Plan entry.
        /// </summary>
        public RunJournalPlan? Plan { get; set; }

        /// <summary>
        /// Case, for Attempt and Trial entries.
        /// </summary>
        public string? CaseId { get; set; }

        /// <summary>
        /// Trial number, for Attempt and Trial entries.
        /// Clamped to 0 or more.
        /// </summary>
        public int? Trial
        {
            get { return _Trial; }
            set { _Trial = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of an attempt.
        /// Clamped to 0 or more.
        /// </summary>
        public long? InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of an attempt.
        /// Clamped to 0 or more.
        /// </summary>
        public long? OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when the tokens of an attempt were estimated.
        /// </summary>
        public bool? TokensEstimated { get; set; }

        /// <summary>
        /// Whether the answer of an attempt was empty, or null when it failed. Any value is valid.
        /// </summary>
        public bool? EmptyAnswer { get; set; }

        /// <summary>
        /// Model name in the response of an attempt.
        /// </summary>
        public string? ServedModel { get; set; }

        /// <summary>
        /// Result of a trial.
        /// </summary>
        public TrialResult? Result { get; set; }

        /// <summary>
        /// Transcript of a trial, when the run keeps it.
        /// </summary>
        public TrialTranscript? Transcript { get; set; }

        /// <summary>
        /// Requests to the judge while grading a trial.
        /// Clamped to 0 or more.
        /// </summary>
        public int? JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the judge for this trial, or null when no request was measured. Negative values become 0.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the judge for this trial, or null when no request was measured. Negative values become 0.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost of the judge for this trial in US dollars, or null when it is not known. Negative values become 0.
        /// </summary>
        public decimal? JudgeCostUsd
        {
            get { return _JudgeCostUsd; }
            set { _JudgeCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when some of these token counts were estimated, otherwise null.
        /// </summary>
        public bool? JudgeTokensEstimated { get; set; }

        /// <summary>
        /// Why tool cases do not apply, or why the run ended incomplete.
        /// </summary>
        public string? Reason { get; set; }

        /// <summary>
        /// For Resumed: errored trials that run again from here on, or null when none do. Negative values become 0.
        /// Default null. Minimum 0.
        /// </summary>
        public int? RepeatedTrials
        {
            get { return _RepeatedTrials; }
            set { _RepeatedTrials = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// For Ended: true when the run stopped after identical errors or passed its maximum error rate. Null otherwise.
        /// </summary>
        public bool? EndedByErrors { get; set; }

        /// <summary>
        /// For Performance: the result of the step. Null otherwise.
        /// </summary>
        public PerformanceResult? Performance { get; set; }
    }
}

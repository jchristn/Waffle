namespace Waffle.Packs
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// The result of one task.
    /// </summary>
    public class TaskResult
    {
        private string _Pack = "";
        private string _Task = "";
        private int _Trial = 0;
        private Dictionary<string, string> _Labels = new Dictionary<string, string>(StringComparer.Ordinal);
        private PackGraderTypeEnum _Grader = PackGraderTypeEnum.Command;
        private TaskOutcomeEnum _Outcome = TaskOutcomeEnum.NotGraded;
        private double? _Score = null;
        private string _Reason = "";
        private string _Summary = "";
        private List<PackCommandOutcome> _Commands = new List<PackCommandOutcome>();
        private List<PackMutantOutcome> _Mutants = new List<PackMutantOutcome>();
        private List<PackFileOutcome> _Files = new List<PackFileOutcome>();
        private List<PackSeededMatch> _Matched = new List<PackSeededMatch>();
        private List<string> _Missed = new List<string>();
        private List<string> _FalsePositives = new List<string>();
        private int _FalsePositiveCount = 0;
        private int _FindingCount = 0;
        private List<string> _RestoreProblems = new List<string>();
        private List<PackFileChange> _Changes = new List<PackFileChange>();
        private string _Output = "";
        private int _Attempts = 0;
        private long _InputTokens = 0;
        private long _OutputTokens = 0;
        private int _JudgeRequests = 0;
        private long? _JudgeInputTokens = null;
        private long? _JudgeOutputTokens = null;
        private decimal? _JudgeCostUsd = null;
        private long _SubjectMs = 0;
        private long _GradingMs = 0;

        /// <summary>
        /// Pack id. Never null.
        /// </summary>
        public string Pack
        {
            get { return _Pack; }
            set { _Pack = value ?? ""; }
        }

        /// <summary>
        /// Task id. Never null.
        /// </summary>
        public string Task
        {
            get { return _Task; }
            set { _Task = value ?? ""; }
        }

        /// <summary>
        /// Trial number, from 0. Negative values become 0.
        /// </summary>
        public int Trial
        {
            get { return _Trial; }
            set { _Trial = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Labels of the task. Never null.
        /// </summary>
        /// <exception cref="ArgumentNullException">Null.</exception>
        public Dictionary<string, string> Labels
        {
            get { return _Labels; }
            set { _Labels = Guard.NotNull(value); }
        }

        /// <summary>
        /// Grader that judged it.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public PackGraderTypeEnum Grader
        {
            get { return _Grader; }
            set { _Grader = Guard.Defined(value); }
        }

        /// <summary>
        /// Outcome. Default notGraded.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public TaskOutcomeEnum Outcome
        {
            get { return _Outcome; }
            set { _Outcome = Guard.Defined(value); }
        }

        /// <summary>
        /// Part of the grader that was met, 0 to 1, or null when nothing was graded. Out of range values are clamped.
        /// </summary>
        public double? Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Why it did not pass, or empty. Never null.
        /// </summary>
        public string Reason
        {
            get { return _Reason; }
            set { _Reason = value ?? ""; }
        }

        /// <summary>
        /// One line about the grading. Never null.
        /// </summary>
        public string Summary
        {
            get { return _Summary; }
            set { _Summary = value ?? ""; }
        }

        /// <summary>
        /// True when the subject ran out of time.
        /// </summary>
        public bool TimedOut { get; set; }

        /// <summary>
        /// True when the subject failed to answer at all.
        /// </summary>
        public bool SubjectError { get; set; }

        /// <summary>
        /// Whether a limit of the run left no room for the judge. The trial is then not graded, the evaluation is not complete,
        /// and an evaluation that gets this result as finished counts its usage and runs the trial again. Default false.
        /// </summary>
        public bool BudgetReached { get; set; } = false;

        /// <summary>
        /// Commands the grader ran. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackCommandOutcome> Commands
        {
            get { return _Commands; }
            set { _Commands = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Mutants it tried. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackMutantOutcome> Mutants
        {
            get { return _Mutants; }
            set { _Mutants = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Files it compared. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackFileOutcome> Files
        {
            get { return _Files; }
            set { _Files = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Seeded items that were found. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackSeededMatch> Matched
        {
            get { return _Matched; }
            set { _Matched = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Seeded items that were not found. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> Missed
        {
            get { return _Missed; }
            set { _Missed = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Findings that match no item, at most 100 of them. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> FalsePositives
        {
            get { return _FalsePositives; }
            set { _FalsePositives = Guard.NoNulls(value); }
        }

        /// <summary>
        /// All findings that match no item. Negative values become 0.
        /// </summary>
        public int FalsePositiveCount
        {
            get { return _FalsePositiveCount; }
            set { _FalsePositiveCount = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Findings in the output. Negative values become 0.
        /// </summary>
        public int FindingCount
        {
            get { return _FindingCount; }
            set { _FindingCount = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Verdict in the output, or null when there was none.
        /// </summary>
        public string? Verdict { get; set; }

        /// <summary>
        /// What the judge said, or null.
        /// </summary>
        public string? JudgeEvidence { get; set; }

        /// <summary>
        /// Files the grader changed and could not put back. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<string> RestoreProblems
        {
            get { return _RestoreProblems; }
            set { _RestoreProblems = Guard.NoNulls(value); }
        }

        /// <summary>
        /// Files the subject changed. Empty when the caller only asked for grading, or when the workspace
        /// cannot take snapshots. Never null.
        /// </summary>
        /// <exception cref="ArgumentException">Null or contains null.</exception>
        public List<PackFileChange> Changes
        {
            get { return _Changes; }
            set { _Changes = Guard.NoNulls(value); }
        }

        /// <summary>
        /// The end of the final message, at most 65536 characters. Never null.
        /// </summary>
        public string Output
        {
            get { return _Output; }
            set { _Output = value ?? ""; }
        }

        /// <summary>
        /// Times the subject was started. Negative values become 0.
        /// </summary>
        public int Attempts
        {
            get { return _Attempts; }
            set { _Attempts = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens. Negative values become 0.
        /// </summary>
        public long InputTokens
        {
            get { return _InputTokens; }
            set { _InputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens. Negative values become 0.
        /// </summary>
        public long OutputTokens
        {
            get { return _OutputTokens; }
            set { _OutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when the subject reported no usage and tokens were estimated from text length.
        /// </summary>
        public bool TokensEstimated { get; set; }

        /// <summary>
        /// Requests to the judge, retries included. Default 0. Negative values become 0.
        /// </summary>
        public int JudgeRequests
        {
            get { return _JudgeRequests; }
            set { _JudgeRequests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Input tokens of the judge, or null when no request to a judge was measured. They are no part of InputTokens.
        /// Default null. Negative values become 0.
        /// </summary>
        public long? JudgeInputTokens
        {
            get { return _JudgeInputTokens; }
            set { _JudgeInputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Output tokens of the judge, or null when no request to a judge was measured. They are no part of OutputTokens.
        /// Default null. Negative values become 0.
        /// </summary>
        public long? JudgeOutputTokens
        {
            get { return _JudgeOutputTokens; }
            set { _JudgeOutputTokens = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Cost of the judge in US dollars, or null when it used nothing or its prices are not known. It is no part of
        /// the cost of the subject. Default null. Negative values become 0.
        /// </summary>
        public decimal? JudgeCostUsd
        {
            get { return _JudgeCostUsd; }
            set { _JudgeCostUsd = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether some token counts of the judge were estimated, because it does not report usage. Default false.
        /// </summary>
        public bool JudgeTokensEstimated { get; set; } = false;

        /// <summary>
        /// Milliseconds the subject worked. Negative values become 0.
        /// </summary>
        public long SubjectMs
        {
            get { return _SubjectMs; }
            set { _SubjectMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Milliseconds spent grading. Negative values become 0.
        /// </summary>
        public long GradingMs
        {
            get { return _GradingMs; }
            set { _GradingMs = Guard.AtLeastZero(value); }
        }
    }
}

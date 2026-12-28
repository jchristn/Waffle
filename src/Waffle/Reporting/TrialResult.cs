namespace Waffle.Reporting
{
    using System;
    using System.Collections.Generic;
    using Waffle.Graders;
    using Waffle.Subjects;

    /// <summary>
    /// One trial of one case.
    /// </summary>
    public class TrialResult
    {
        private int _Trial = 1;
        private double _Score = 0;
        private long _DurationMs = 0;
        private int _Requests = 0;
        private int _Retries = 0;
        private List<CheckResult> _Checks = new List<CheckResult>();
        private TrialStatusEnum _Status = TrialStatusEnum.Graded;

        /// <summary>
        /// One-based trial number.
        /// </summary>
        public int Trial
        {
            get { return _Trial; }
            set { _Trial = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Status.
        /// </summary>
        /// <exception cref="ArgumentOutOfRangeException">Not a known value.</exception>
        public TrialStatusEnum Status
        {
            get { return _Status; }
            set { _Status = Guard.Defined(value); }
        }

        /// <summary>
        /// Fraction of required graded checks that passed; 0 for an error.
        /// </summary>
        public double Score
        {
            get { return _Score; }
            set { _Score = Guard.Fraction(value); }
        }

        /// <summary>
        /// Duration in milliseconds.
        /// </summary>
        public long DurationMs
        {
            get { return _DurationMs; }
            set { _DurationMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Token usage.
        /// </summary>
        public TokenUsage? Usage { get; set; }

        /// <summary>
        /// Requests sent.
        /// </summary>
        public int Requests
        {
            get { return _Requests; }
            set { _Requests = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Retries.
        /// </summary>
        public int Retries
        {
            get { return _Retries; }
            set { _Retries = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Error message for an errored trial (no secrets).
        /// </summary>
        public string? Error { get; set; }

        /// <summary>
        /// Check results.
        /// </summary>
        public List<CheckResult> Checks
        {
            get { return _Checks; }
            set { _Checks = value ?? new List<CheckResult>(); }
        }

        /// <summary>
        /// Key into the report transcripts, when retained.
        /// </summary>
        public string? TranscriptRef { get; set; }

        /// <summary>
        /// True when the trial reached its time limit. Default false.
        /// </summary>
        public bool TimedOut { get; set; } = false;

        /// <summary>
        /// True when a reply of the trial was cut off at a token limit. A ranking leaves out runs with many of them. Reports of older
        /// versions do not say it. Default false.
        /// </summary>
        public bool Truncated { get; set; } = false;

        /// <summary>
        /// Whether the endpoint read only a part of the prompt. The trial then has the status NotApplicable and no grade.
        /// </summary>
        public bool PromptCut { get; set; } = false;
    }
}

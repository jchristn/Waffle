namespace Waffle.Execution
{
    using System;
    using System.Collections.Generic;
    using Waffle.Reporting;

    /// <summary>
    /// Timing and attempts of one trial, complete once the trial has ended. This is the one place where every measurement of
    /// a trial comes together: the wait for a place, each subject and judge attempt, and the grading time.
    /// </summary>
    public class TrialMeasurement
    {
        private string _RunId = "";
        private string _CaseId = "";
        private string _Template = "";
        private string _Dimension = "";
        private string _SubDimension = "";
        private int _Trial = 1;
        private double _PlaceWaitMs = 0;
        private double _SubjectMs = 0;
        private double _GradingMs = 0;
        private List<AttemptMeasurement> _Attempts = new List<AttemptMeasurement>();
        private TrialResult _Result = new TrialResult();
        private TrialTranscript _Transcript = new TrialTranscript();

        /// <summary>
        /// Run id.
        /// Null becomes empty.
        /// </summary>
        public string RunId
        {
            get { return _RunId; }
            set { _RunId = value ?? ""; }
        }

        /// <summary>
        /// Case id.
        /// Null becomes empty.
        /// </summary>
        public string CaseId
        {
            get { return _CaseId; }
            set { _CaseId = value ?? ""; }
        }

        /// <summary>
        /// Template id.
        /// Null becomes empty.
        /// </summary>
        public string Template
        {
            get { return _Template; }
            set { _Template = value ?? ""; }
        }

        /// <summary>
        /// Dimension id.
        /// Null becomes empty.
        /// </summary>
        public string Dimension
        {
            get { return _Dimension; }
            set { _Dimension = value ?? ""; }
        }

        /// <summary>
        /// Sub-dimension id.
        /// Null becomes empty.
        /// </summary>
        public string SubDimension
        {
            get { return _SubDimension; }
            set { _SubDimension = value ?? ""; }
        }

        /// <summary>
        /// Trial number, from 1.
        /// Clamped to 1 or more.
        /// </summary>
        public int Trial
        {
            get { return _Trial; }
            set { _Trial = Math.Max(1, value); }
        }

        /// <summary>
        /// When the trial began to wait for its place, in UTC.
        /// </summary>
        public DateTime QueuedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// When the trial got its place, in UTC.
        /// </summary>
        public DateTime StartedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Time spent waiting for a place within the concurrency limits, in milliseconds.
        /// Clamped to 0 or more.
        /// </summary>
        public double PlaceWaitMs
        {
            get { return _PlaceWaitMs; }
            set { _PlaceWaitMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent on the conversation with the subject, tools, retries and waits included, in milliseconds.
        /// Clamped to 0 or more.
        /// </summary>
        public double SubjectMs
        {
            get { return _SubjectMs; }
            set { _SubjectMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Time spent grading, the judge included, in milliseconds.
        /// Clamped to 0 or more.
        /// </summary>
        public double GradingMs
        {
            get { return _GradingMs; }
            set { _GradingMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// True when the trial reached its time limit.
        /// </summary>
        public bool TimedOut { get; set; } = false;

        /// <summary>
        /// Subject attempts, then judge attempts, in the order they ended.
        /// Null becomes empty.
        /// </summary>
        public List<AttemptMeasurement> Attempts
        {
            get { return _Attempts; }
            set { _Attempts = value ?? new List<AttemptMeasurement>(); }
        }

        /// <summary>
        /// Result. Its status is NotRun when the run stopped during the trial.
        /// Null becomes an empty result.
        /// </summary>
        public TrialResult Result
        {
            get { return _Result; }
            set { _Result = value ?? new TrialResult(); }
        }

        /// <summary>
        /// Transcript, as far as the trial got.
        /// Null becomes an empty transcript.
        /// </summary>
        public TrialTranscript Transcript
        {
            get { return _Transcript; }
            set { _Transcript = value ?? new TrialTranscript(); }
        }
    }
}

namespace Waffle.Cli.Tui.Services
{
    using System;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Threading;
    using Waffle.Reporting;

    /// <summary>
    /// One evaluation run in the TUI: its settings, state, live progress, failures and result. Mutated only on the UI
    /// thread (the run manager posts every change), so screens read it without locks.
    /// </summary>
    public class RunHandle
    {
        private RunStateEnum _State = RunStateEnum.Queued;

        /// <summary>
        /// Most failures kept for display. The count keeps going.
        /// </summary>
        public const int MaxFailures = 500;

        private readonly List<RunFailure> _Failures = new List<RunFailure>();

        /// <summary>
        /// Session-unique number, starting at 1.
        /// </summary>
        public int Id { get; }

        /// <summary>
        /// Settings of the run. Not changed after the run is queued.
        /// </summary>
        public EvaluationDraft Draft { get; }

        /// <summary>
        /// Model evaluated.
        /// </summary>
        public string Model
        {
            get { return Draft.Model; }
        }

        /// <summary>
        /// State.
        /// </summary>
        public RunStateEnum State
        {
            get { return _State; }
            internal set { _State = CliGuard.Defined(value); }
        }

        /// <summary>
        /// When it was queued.
        /// </summary>
        public DateTime QueuedUtc { get; internal set; } = DateTime.UtcNow;

        /// <summary>
        /// When it started, or null while queued.
        /// </summary>
        public DateTime? StartedUtc { get; internal set; } = null;

        /// <summary>
        /// When it ended, or null while queued or running.
        /// </summary>
        public DateTime? FinishedUtc { get; internal set; } = null;

        /// <summary>
        /// Latest progress, or null before the first update.
        /// </summary>
        public EvaluationProgress? Progress { get; internal set; } = null;

        /// <summary>
        /// The most recent failures, oldest first, at most MaxFailures.
        /// </summary>
        public IReadOnlyList<RunFailure> Failures
        {
            get { return _Failures; }
        }

        /// <summary>
        /// Failed checks and errored trials seen so far, including those no longer kept.
        /// </summary>
        public int FailureCount { get; private set; } = 0;

        /// <summary>
        /// The report, once written.
        /// </summary>
        public EvaluationReport? Report { get; internal set; } = null;

        /// <summary>
        /// Path of the JSON report, once written.
        /// </summary>
        public string? ReportPath { get; internal set; } = null;

        /// <summary>
        /// Journal of the run, or null when it is complete, when none is kept, or when another run continues it.
        /// </summary>
        public string? JournalPath { get; internal set; } = null;

        // Path of the JSON report as soon as it is written, on any thread. ReportPath follows on the UI thread, if that still runs.
        internal volatile string? Written = null;

        // Path of the journal as soon as it is chosen, on any thread.
        internal volatile string? Journal = null;

        /// <summary>
        /// Journal this run continues, or null for a new run.
        /// </summary>
        public string? ResumeFrom { get; }

        /// <summary>
        /// Why the run failed, or null.
        /// </summary>
        public string? Error { get; internal set; } = null;

        /// <summary>
        /// True while queued or running.
        /// </summary>
        public bool IsActive
        {
            get { return State == RunStateEnum.Queued || State == RunStateEnum.Running; }
        }

        internal CancellationTokenSource Cancellation { get; } = new CancellationTokenSource();

        /// <summary>
        /// Create a handle.
        /// </summary>
        /// <param name="id">Session-unique number.</param>
        /// <param name="draft">Settings; the handle keeps its own copy.</param>
        /// <param name="resumeFrom">Journal to continue, or null for a new run.</param>
        public RunHandle(int id, EvaluationDraft draft, string? resumeFrom = null)
        {
            ResumeFrom = resumeFrom;
            ArgumentNullException.ThrowIfNull(draft);
            ArgumentOutOfRangeException.ThrowIfNegative(id);
            Id = id;
            Draft = draft.Clone();
        }

        /// <summary>
        /// Fraction of trials done, 0 to 1.
        /// </summary>
        public double Fraction
        {
            get
            {
                if (State == RunStateEnum.Completed) return 1;
                if (Progress == null || Progress.TotalTrials < 1) return 0;
                return Math.Max(0, Math.Min(1, (double)Progress.CompletedTrials / Progress.TotalTrials));
            }
        }

        /// <summary>
        /// Overall compliance so far (mean of graded trials across dimensions), or the report's overall score once done.
        /// </summary>
        public double? ScoreSoFar
        {
            get
            {
                if (Report != null) return Report.Overall.Score;
                if (Progress == null) return null;
                double sum = 0;
                int n = 0;
                foreach (DimensionProgress d in Progress.Dimensions)
                {
                    if (d.GradedTrials < 1) continue;
                    sum += d.ScoreSum;
                    n += d.GradedTrials;
                }
                return n > 0 ? sum / n : (double?)null;
            }
        }

        /// <summary>
        /// Time spent running, or since queued when not started.
        /// </summary>
        /// <param name="nowUtc">Current time. Any value is valid.</param>
        /// <returns>Elapsed time.</returns>
        public TimeSpan Elapsed(DateTime nowUtc)
        {
            if (StartedUtc == null) return TimeSpan.Zero;
            DateTime end = FinishedUtc ?? nowUtc;
            return CliGuard.AtLeastZero(end - StartedUtc.Value);
        }

        /// <summary>
        /// A short state text, for example "Running 12/40", "Completed 0.81" or "Failed".
        /// </summary>
        /// <returns>Text.</returns>
        public string Describe()
        {
            switch (State)
            {
                case RunStateEnum.Running:
                    if (Progress == null) return "Starting";
                    return "Running " + Progress.CompletedTrials.ToString(CultureInfo.InvariantCulture) + "/" + Progress.TotalTrials.ToString(CultureInfo.InvariantCulture);
                case RunStateEnum.Completed:
                    return (Report != null && !Report.Complete ? "Incomplete " : "Completed ") + TuiText.Score(ScoreSoFar);
                default:
                    return State.ToString();
            }
        }

        internal void AddFailure(RunFailure failure)
        {
            FailureCount++;
            _Failures.Add(failure);
            if (_Failures.Count > MaxFailures) _Failures.RemoveRange(0, _Failures.Count - MaxFailures);
        }
    }
}

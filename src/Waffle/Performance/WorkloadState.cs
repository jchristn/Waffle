namespace Waffle.Performance
{
    using System;
    using Waffle.Execution;
    using Waffle.Reporting;

    /// <summary>
    /// Progress of a running workload. The runner's lock guards it.
    /// </summary>
    internal sealed class WorkloadState
    {
        private int _Finished = 0;
        private int _Interrupted = 0;
        private int _FailuresInARow = 0;
        private volatile ReportMessage? _Stopped = null;
        private double _HeldMs = 0;

        internal PlannedWorkload Plan { get; }

        internal RateLimiter Rate { get; }

        /// <summary>
        /// Measured iterations that ran to a success or a final failure.
        /// </summary>
        internal int Finished
        {
            get { return _Finished; }
            set { _Finished = Guard.AtLeastZero(value); }
        }

        internal int Interrupted
        {
            get { return _Interrupted; }
            set { _Interrupted = Guard.AtLeastZero(value); }
        }

        internal int FailuresInARow
        {
            get { return _FailuresInARow; }
            set { _FailuresInARow = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Whether a measured request was sent. Waits before it are not part of the duration.
        /// </summary>
        internal bool Began { get; set; }

        /// <summary>
        /// Time after the first measured request in which other work held the place of the next one.
        /// </summary>
        internal double HeldMs
        {
            get { return _HeldMs; }
            set { _HeldMs = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Why the workload stopped, or null.
        /// </summary>
        internal ReportMessage? Stopped
        {
            get { return _Stopped; }
            set { _Stopped = value; }
        }

        // The lease that all requests of the workload share, or null when each takes its own.
        internal IDisposable? Lease { get; set; }

        internal WorkloadState(PlannedWorkload plan, RateLimiter rate)
        {
            ArgumentNullException.ThrowIfNull(plan);
            ArgumentNullException.ThrowIfNull(rate);
            Plan = plan;
            Rate = rate;
        }
    }
}

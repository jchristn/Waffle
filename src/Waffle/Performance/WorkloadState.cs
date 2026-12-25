namespace Waffle.Performance
{
    using System;
    using Waffle.Execution;

    /// <summary>
    /// Progress of a running workload. The runner's lock guards it.
    /// </summary>
    internal sealed class WorkloadState
    {
        private int _Finished = 0;
        private int _Interrupted = 0;
        private int _FailuresInARow = 0;
        private volatile string? _StopReason = null;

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

        internal string? StopReason
        {
            get { return _StopReason; }
            set { _StopReason = value; }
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

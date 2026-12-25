namespace Waffle.Server.Core.Results
{
    using System;

    /// <summary>
    /// What was measured of a trial and is not in the report.
    /// </summary>
    public sealed class TrialTiming
    {
        private DateTime _StartedUtc = Require.Now();
        private double _StartOffsetMs = 0;
        private double _QueueMs = 0;
        private double _GradingMs = 0;

        /// <summary>
        /// When the trial started, in UTC. Default now.
        /// </summary>
        public DateTime StartedUtc
        {
            get { return _StartedUtc; }
            set { _StartedUtc = Require.Utc(value); }
        }

        /// <summary>
        /// Milliseconds from the start of the run. Minimum 0. Default 0.
        /// </summary>
        public double StartOffsetMs
        {
            get { return _StartOffsetMs; }
            set { _StartOffsetMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Milliseconds the trial waited for its place. Minimum 0. Default 0.
        /// </summary>
        public double QueueMs
        {
            get { return _QueueMs; }
            set { _QueueMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Milliseconds grading took. Minimum 0. Default 0.
        /// </summary>
        public double GradingMs
        {
            get { return _GradingMs; }
            set { _GradingMs = Require.AtLeastZero(value); }
        }

        /// <summary>
        /// Kind of failure, or null when the trial did not fail. Default null.
        /// </summary>
        public string? ErrorClass { get; set; }
    }
}

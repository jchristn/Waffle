namespace Waffle.Performance
{
    /// <summary>
    /// Progress of a performance measurement, reported when a workload starts and after each attempt.
    /// </summary>
    public class PerformanceProgress
    {
        private string _Workload = "";
        private long _Completed = 0;
        private long _Planned = 0;

        /// <summary>
        /// Workload that is running.
        /// Not null.
        /// </summary>
        public string Workload
        {
            get { return _Workload; }
            set { _Workload = Guard.NotNull(value); }
        }

        /// <summary>
        /// Iterations finished, warm-up included. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long Completed
        {
            get { return _Completed; }
            set { _Completed = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// Iterations planned, warm-up included. Minimum 0; a lower number becomes 0.
        /// </summary>
        public long Planned
        {
            get { return _Planned; }
            set { _Planned = Guard.AtLeastZero(value); }
        }

        /// <summary>
        /// The attempt that just ended, or null when a workload starts.
        /// </summary>
        public PerformanceSample? Sample { get; set; }
    }
}
